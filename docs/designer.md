# Designer: the app, code model, design-time catalog, design surface and inspector

> How to run the NativeForms Designer and launch it from your IDE, how it reads a form's `.Designer.cs` and writes it back without losing a byte it did not mean to change, how it knows the controls it designs without reflection, how the design surface edits them, and how the property grid, the events tab and the outline do.

This page covers the designer (epic #115): [the designer app](#the-designer-app) with its
[IDE launch](#launching-it-from-your-ide) and [item template](#the-item-template) (#114), the code model
(#110) with [the move of non-UI code on save](#moving-code-out-of-the-designer-file-on-save), the design-time catalog (#111), including
[custom controls in the designer](#custom-controls-in-the-designer), the
[design surface](#the-design-surface) (#112), and the
[property grid, events and outline](#property-grid-events-and-outline) (#113).

## The designer app

![Print estimate on GTK: the Estimated total panel selected with its margin, border and padding drawn around it, and Alt held over Copy quote showing the distances to it and to the form](screenshots/designer-gtk.png)

Open the [print estimate example](../examples/PrintQuote/) from the repository root with
`dotnet run --project NativeForms.Designer -c Release -- examples/PrintQuote/QuoteForm.cs`.

`NativeForms.Designer` is a NativeForms application that hosts the parts described below, in a
[shell](#the-window) built from the toolkit's own `Ribbon`, `Backstage` and `DockPanel`: the toolbox on
the left, the design surface with its component tray in the middle, the outline over the property and
events grid on the right, and the rule findings along the bottom. It ships as the dotnet tool
`nativeforms-designer`:

```sh
dotnet tool install --global Hawkynt.NativeForms.Designer
nativeforms-designer MainForm.cs                         # or MainForm.Designer.cs
nativeforms-designer MainForm.cs --project App.csproj    # name the project instead of searching
```

| Argument | Meaning |
|---|---|
| `<file>` | Either half of the form. The designer opens `MyForm.Designer.cs` and uses `MyForm.cs` next to it (its name may differ in case). Without a file the window opens empty; **Open** (Ctrl+O, or in the File backstage) opens one. |
| `--project <path>`, `-p`, `--project=<path>` | The project the form belongs to. Without it, the nearest folder upwards with one `.csproj` (or, with several, the one named like its folder) is used. The status line shows it. |
| `-h`, `--help` | The usage text. |

What the app does with the files:

- **It never compiles or instantiates your form.** A generic form with only a private constructor
  opens, takes edits and saves like any other.
- **Save** (Ctrl+S) writes what changed: `MyForm.Designer.cs`, and `MyForm.cs` when a handler stub, a
  rename or a [move](#moving-code-out-of-the-designer-file-on-save) changed it (it is created when it did
  not exist). Code that is not UI initialization moves out of `MyForm.Designer.cs` first, and the status
  line reports what moved. Each file keeps its byte-order mark (UTF-8,
  UTF-8 with BOM, UTF-16 LE/BE) and its line endings. Every write goes to a temporary file that then
  replaces the original in one rename, so a failed save leaves the old file intact. A file that is
  neither UTF-8 nor UTF-16 is refused instead of being mangled.
- **The dirty flag.** The title shows `MyForm.Designer.cs*` while either file differs from what is on
  disk. Undoing back to the saved state clears it.
- **Closing** the window, or opening another form, with unsaved changes asks *Save the changes?*: Yes
  saves (and stays open if the save fails), No discards, Cancel stays.
- **Edits made elsewhere.** The open files are checked every second. When another program changed
  either one, a clean document reloads. A document with unsaved changes is merged three ways: the
  last saved text is the base, the designer's text is one side and the file on disk the other. When
  the two sides changed different lines, both sets of changes are kept, the document is reparsed, and
  the merge is one undo step; the status line says so. When both changed the same lines differently,
  the designer asks: reload and lose your changes, or keep them, which the next save writes over the
  file. The question names each conflict (`MyForm.Designer.cs: line 13 here, line 13 on disk`). A
  change that breaks the file is reported once and the document stays as it was.
- **New** (Ctrl+N) asks for a name, a namespace (the project's `RootNamespace` by default) and
  a base (`Form` or `UserControl`). It writes both files in the [item template](#the-item-template)'s
  shape and opens them; existing files are never overwritten.
- **Save As** (Ctrl+Shift+S) takes either half's new file name, writes both halves there and renames the type
  in them: its declarations, constructors and finalizer, its uses inside its own parts, the
  `// MyForm` comment and the `this.Name` value. The old files stay; the window switches to the new
  ones. An existing target is refused.
- **A user control** whose `: UserControl` lives in `MyControl.cs` is designed as a user control.
- **Undo, Redo and Delete** are on the Home tab. They are also the surface's own Ctrl+Z, Ctrl+Y and Del
  while it has the focus. As ribbon shortcuts they would fire inside the property grid's editors too.
- **The toolbox** lists the catalog's toolbox types by what they are for, each with its [icon](#icons):
  the project's own controls, then **Common controls**, **Text input**, **Selectors**, **Date and time**,
  **Data and visualization**, **Containers and layout**, **Menus and navigation** and **Components**, and
  the groups of other libraries after them. Drag an item onto the surface, or
  double-click it (or press Enter) to add it to the selected container, else to the form. The Insert tab
  does the same with one click.
- **The project's own controls** join the toolbox when a form opens inside a project. See
  [the project's catalog](#the-projects-own-controls).
- Double-clicking a component creates or finds its default event handler in `MyForm.cs`. The status
  line names it, and it is written on save.
- **The View tab** switches the [theme](#themes), the accent colour and the form preview.

### The window

The window shows the toolkit's shell controls at work.

**The ribbon.** Every command is one `ShellCommand`: the ribbon, the hamburger menu and the backstage
show it with the same text, icon, state and shortcut, and its tooltip names the shortcut.

| Tab | Groups |
|---|---|
| Home | Undo, Redo, Delete, alignment and its reference, equal sizing, distribution, horizontal and vertical flips, and 90° layout rotation |
| Insert | The toolbox's categories in the same order, a button per control; the groups fold into drop-down buttons when the window is too narrow for them, and a library's category of more than 18 controls splits into alphabetical groups (`Gauges A–K`) |
| Layout | Snap mode and grid size, independent targets and tolerance, tab order and docking |
| Code | View (Code F7, Design Shift+F7), Files (the designer file, reopen closed Ctrl+Shift+T), the selected component's default event handler |
| View | Panes (Toolbox, Outline, Properties, Errors), Zoom (in, out, 100%, a level from 25% to 400%), Show (rulers, grid, clear guides), Reset layout, Theme, Accent, Form preview, Form theme (New theme, Edit theme), Accessibility (Vision simulation) |
| Tools | MCP: [serve the open form over MCP](#the-mcp-server), copy the token |
| *Type* | A contextual tab named after the selected control's type: Dock, its default handler, Delete |

The Quick Access Toolbar holds Save, Undo and Redo. **File** (Alt+F) opens the backstage: New, Open,
Save, Save As, **Recent** (the last twelve forms, plus pinned ones, with Open, Pin and Remove),
**Settings** (theme, accent, form preview), **About** and Exit.

**Narrow windows.** Below 640 px the ribbon minimizes to its tab strip (a tab click still drops its
groups) and a hamburger button joins the Quick Access Toolbar. Its menu has every command: File with
Recent, a menu per tab, and Rules. A wider window gets the ribbon back as it was.

**Panes.** A `DockPanel` holds the Toolbox (left), the Outline over the Properties (right), the Errors
(bottom) and the design surface in the document well. Drag a pane by its caption or tab to dock it
elsewhere, float it, or pin it to an edge. Closing a pane hides it; its View button brings it back where
it was. The arrangement is saved with the settings when the window closes and restored on the next
start. **Reset layout** puts the panes back and forgets the saved one. The Errors pane lists
[rule findings](#the-rule-engine) and [code diagnostics](#live-diagnostics). Activate a row to
select the component or jump to the source.

**Shortcuts.** Ctrl+N new, Ctrl+O open, Ctrl+S save, Ctrl+Shift+S save as, F4 properties, Ctrl+Alt+X
toolbox, Alt+F the backstage, Ctrl+Plus / Ctrl+Minus / Ctrl+0 zoom in, out and to 100%, F7 code,
Shift+F7 design, Ctrl+Shift+T reopen a closed code tab.

**The code view.** F7, or **Code** on a document's Design|Code switch, opens `MyForm.cs` as a tab
beside the design (`MyForm.cs [Design]`); Shift+F7 or **Design** goes back. **Designer file** opens
`MyForm.Designer.cs`, read-only under a "Written by the designer" bar whose **Edit anyway** allows
editing. Both are `CodeTextBox`es with line numbers and C# colouring.

![The designer's code view on GTK: QuoteForm.cs in a code tab beside the design, with the Design|Code switch on top and the file's encoding in the status bar](screenshots/designer-code-gtk.png)

- **One history.** An edit in a code tab goes into the form's `DesignHistory`, a run of typing as one
  step, so Ctrl+Z in a code tab or on the surface undoes the last change of either file, in order. A
  change made anywhere else (the surface, the property grid, a handler stub, an undo) shows in the open
  tabs.
- **Parse errors keep the design.** A `.Designer.cs` edit that does not parse leaves the surface on the
  last text that did; the tab shows the first error (`Line 13: ; expected`) in a red bar, the Errors pane
  lists it (activating the row selects it in the code), and Save says why it cannot save until the text
  parses again.
- **Documents.** A tab's title gets a `*` while its file has unsaved changes. A code tab closes from its
  close button or a middle-click, and Ctrl+Shift+T reopens the last one closed. The status bar shows the
  active file's encoding and line break (`UTF-8 BOM · CRLF`); the editor works in `\n`, and a save
  writes the file's own line break and byte-order mark again. Opening another form closes the old one's
  code tabs.
- **Navigation.** `ShowCode(file, start, length)` opens one of the form's files and selects the range
  (offsets in the file's text, CRLF counted as two). A double-click on a component or an event row opens
  the handler with the caret on the first line of its body. `CodeDocumentOpened` is the hook for
  language services.

**Rulers, guides and zoom.** The surface sits in a `DesignRulerFrame`: a `Ruler` above and left of it
and scroll bars. The rulers count design pixels at any zoom, follow the scrolling, draw the pointer as a
hairline and shade the primary selection's span. Drag out of a ruler onto the form to add a guide; edges
snap to it like to a sibling's edge. Drag its marker along the ruler to move it, or off the ruler (away
from the form) to remove it; **Clear guides** removes them all. Ctrl+wheel zooms around the pointer,
the wheel scrolls (Shift: sideways). **Grid** draws dots at the grid pitch (**Grid size**, 8 px by
default), left out while zoomed out so far that they would be under 4 px apart. Rulers, grid and grid
size are saved with the settings.

**Box model.** The one selected control shows its box model on the surface, in browser developer-tools
colours: the margin in orange outside it, the border (from `BorderStyle`) in yellow on its edge and the
padding in green inside it. A control that is not docked draws a violet line from each anchored edge to
its container's padded client area, labelled with the distance the anchor keeps. A docked control marks
the edges it is docked to in teal. Alt+hover distances replace the anchor lines while they show. The
form shows its padding. **View > Box model** switches it off; the choice is saved with the settings.

**The status bar** shows the last message, the pointer in design pixels, the selection's name,
location and size, the findings count, the active file's encoding and line break, and the zoom, whose
drop-down lists the zoom levels.

### Themes

The designer shows off `Application.Theme`. **Theme** on the View tab (or **File > Settings**) offers
three choices:

- **System** (the default) follows the desktop's light or dark setting as it changes.
- **Light** and **Dark** pick one theme explicitly.

The switch takes effect at once: every pane repaints, and native widgets take the new colours. The
designer's own light and dark themes use a current palette and rounded buttons. They take the
desktop's fonts and metrics, so they fit the platform. **Accent** keeps the desktop's accent
colour or picks one of six (Blue, Teal, Green, Purple, Orange, Red). Selection colours derive from the
accent, with text that keeps at least 4.5:1 contrast.

On a high-contrast desktop the designer uses the desktop's own theme, and Theme and Accent are
disabled. The designer follows a change to or from high contrast at run time.

The design surface keeps showing the form in the theme the app will run in: the desktop's, whatever
theme the designer chrome uses. **Form preview** switches only the form between System, the
toolkit's Light (`DefaultTheme`) and Dark (`DarkTheme`). It does this with `Control.ThemeOverride` on
the form, so the toolbox, the grids and the menus keep their theme.

**The preview switcher** above the surface (next to the Design|Code switch) offers System, Light,
Dark, **High contrast** (`HighContrastTheme`) and every `*.nftheme` theme resource in the project's
folder (subfolders too, without `bin`, `obj` and hidden folders), by its name. The form renders in the
chosen theme at once. The built-in choices are the saved **Form preview** setting; a project theme is
picked per session.

**The theme editor.** **New theme** on the View tab starts a theme from the one the form is previewed in,
**Edit theme** opens the previewed project theme, and **File > Open** opens any `*.nftheme`. Each is a
document tab:

- a `PropertyGrid` of the entries grouped by area (Theme: name and base; Surfaces; Lines; Text; Accent;
  Font; Metrics), colours through the grid's colour picker. Setting an entry back to its base theme's
  value removes the override, so the file states only what differs;
- a contrast check on every text/background pair (`ControlText` on the control, window and field
  backgrounds, `SelectionText` on `SelectionBackground`, `HeaderText` on `HeaderBackground`). A pair
  below 4.5:1 (WCAG 2 AA) marks both rows and fills a warning bar with the ratios;
- a sample board: one captioned sample of every control in the toolbox, painted in the theme;
- **Import from system** replaces the entries with the desktop's current theme; **Save** writes the
  file (asking where for a new theme, in the project's folder).

![The theme editor on GTK: the entries in a property grid, a low-contrast warning, and the sample board](screenshots/designer-theme-gtk.png)

While a theme is open in the editor and previewed, each change repaints the sample board and the form
at once. Closing a changed theme, or the window, asks whether to save it.

### Vision simulation

View > Vision simulation opens a pane beside the Errors. It renders the form off-screen, in the theme it
is previewed in, and shows it next to the same picture as seen with:

| Mode | Model |
|---|---|
| Protanopia, deuteranopia | Viénot, Brettel and Mollon (1999) |
| Protanomaly, deuteranomaly | Machado, Oliveira and Fernandes (2009), by severity (between their 0.1 steps the matrices are interpolated) |
| Tritanopia, tritanomaly | Brettel, Viénot and Mollon (1997), two half-planes; tritanomaly blends with the original by severity |
| Achromatopsia | Every pixel a grey of its relative luminance (0.2126 R + 0.7152 G + 0.0722 B) |
| Blurred vision (low acuity) | A Gaussian blur, sigma up to 8 px at full severity |
| Reduced contrast | Every colour pulled towards mid-grey, down to 10% of the contrast at full severity |

The simulation works in linear sRGB. The constants are the precomputed sRGB ones of libDaltonLens
(public domain). The severity slider is enabled for the modes that take one. **Side by side** shows
the normal rendering beside the simulated one, and **Export…** saves what the pane shows as a PNG. The
picture follows every edit and every change of the form preview. For the OS high-contrast theme, preview
the form in High contrast. The simulation also updates while you edit the form in code view.

`VisionSimulation` (NativeForms.Design) does the work on any pixels, and `form.render` takes `vision`
and `severity`, so a tool host can render the form as seen.

![The vision simulation on GTK: a red Failed and a green Passed status, both olive under deuteranopia](screenshots/designer-vision-gtk.png)

The choices, the pane layout and the recent forms are saved in `settings.json` under the user's application-data folder
(`NativeForms/Designer`). The environment variable `NATIVEFORMS_DESIGNER_SETTINGS` points the designer
at another file. A missing or unreadable file means System, the desktop's accent and System.

### Launching it from your IDE

The tool takes the file as its only argument, so every IDE can launch it on the selected file.

**Visual Studio, "Open With".** In Solution Explorer, right-click a `MyForm.cs`, choose
**Open With...**, then **Add...**, and fill in:

| Field | Value |
|---|---|
| Program | `%USERPROFILE%\.dotnet\tools\nativeforms-designer.exe` |
| Arguments | *(empty: Visual Studio appends the file)* |
| Friendly name | `NativeForms Designer` |

Choose **Set as Default** to open forms in the designer by double-click.

**Visual Studio, External Tools.** **Tools > External Tools... > Add**:

| Field | Value |
|---|---|
| Title | `NativeForms &Designer` |
| Command | `%USERPROFILE%\.dotnet\tools\nativeforms-designer.exe` |
| Arguments | `"$(ItemPath)" --project "$(ProjectPath)"` |
| Initial directory | `$(ItemDir)` |

**VS Code.** Add a task to `.vscode/tasks.json` and run it with **Tasks: Run Task** while the form is
the active editor:

```json
{
  "version": "2.0.0",
  "tasks": [
    {
      "label": "NativeForms Designer",
      "type": "process",
      "command": "nativeforms-designer",
      "args": ["${file}"],
      "presentation": { "reveal": "never" },
      "problemMatcher": []
    }
  ]
}
```

**Rider.** **Settings > Tools > External Tools > +**: Program `nativeforms-designer` (or the full path
under `~/.dotnet/tools`), Arguments `"$FilePath$"`, Working directory `$FileDir$`. Then right-click a form, **External Tools > NativeForms
Designer**, or bind it to a key in **Keymap**.

**Nesting `.Designer.cs` under `.cs`.** SDK-style projects do not nest the two halves by themselves. Add
this once to the project (or a `Directory.Build.props`), and Visual Studio and Rider show
`MyForm.Designer.cs` under `MyForm.cs`:

```xml
<ItemGroup>
  <Compile Update="**\*.Designer.cs">
    <DependentUpon>$([System.String]::Copy('%(Filename)').Replace('.Designer', '')).cs</DependentUpon>
  </Compile>
</ItemGroup>
```

### The item template

`templates/nativeforms-form` is a `dotnet new` item template that creates both halves of a form:

```sh
dotnet new install ./templates/nativeforms-form      # once, from a NativeForms checkout
dotnet new nativeforms-form -n MainForm              # MainForm.cs + MainForm.Designer.cs
dotnet new nativeforms-form -n Picker --generic T    # partial class Picker<T> : Form
dotnet new nativeforms-form -n Dialog --no-default-ctor   # private Dialog() + static Dialog Create()
dotnet new nativeforms-form -n AddressBox --base UserControl   # partial class AddressBox : UserControl
```

| Option | Effect |
|---|---|
| `-n <name>` | The form's name and file names. |
| `--generic <T>` | Makes the form generic with that type parameter, in both halves. |
| `--no-default-ctor` | A private constructor and a `static Create()` factory instead of a public parameterless constructor. |
| `--base UserControl` | A user control instead of a form, sized 320×240 and without a caption, as File > New writes it. |
| `--namespace <ns>` | The namespace. Default: the project's `RootNamespace` (the project must be restored), else `MyApp`. |

Every shape compiles against the toolkit and opens in the designer; the tests run the real
`dotnet new` for each.

The template is also a NuGet template package, `Hawkynt.NativeForms.Templates`
(`templates/NativeForms.Templates.csproj`, built by `dotnet pack NativeForms.sln`):

```sh
dotnet new install Hawkynt.NativeForms.Templates     # from a feed
dotnet new install ./dist/Hawkynt.NativeForms.Templates.1.0.0.nupkg   # or from the packed file
```

A test packs it, installs the `.nupkg` into a private `dotnet new` hive and creates a form from it.

### The project's own controls

When the open form belongs to a project, the designer reads that project's controls with Roslyn, from
source. It never builds, loads or instantiates the project. The sources are every `.cs` below the
project's folder, skipping `bin`, `obj` and folders that hold another project. Each
`<ProjectReference>` is read the same way. `<HintPath>` assemblies and the compile assets of the
restored packages (`obj/project.assets.json`) are referenced, so controls of a library package are
listed too.

A type is listed by the generator's rules: public, not abstract, not generic, not `[Obsolete]`, a
public parameterless constructor, and a `Control` or `Component` of the toolkit as a base. Its toolbox
group is its `[DesignerCategory]`, else its assembly's name. `[DesignerBrowsable(false)]` keeps it out
of the toolbox.

The surface shows it as its nearest toolkit base. A `Gauge : Panel` is drawn as a `Panel`, and the
grid lists the `Gauge`'s own properties and events first, then the `Panel`'s. Its own property values
are kept beside the stand-in, so they are shown, edited and written but change nothing on the surface.
A default comes from `[DesignerDefault]`, else from a constant initializer, else it is the type's zero.
A property whose type the toolkit's properties do not use is shown read-only. A control whose nearest
toolkit base cannot be created (`OwnerDrawnControl`) stands in as a `Panel`; a non-visual component
goes to the tray.

A dropped project control is written with its namespace (`new Acme.Gauge()`), because the designer
file imports only the toolkit. A simple name that a project type shares with the toolkit's
(`Acme.Button`) still means the toolkit's in the designer file. The status line counts the controls it
added, or says why they could not be read.

#### User controls

A user control derives from `UserControl` (a `Panel` with a `ClientSize`, as a form has) and is
designed like a form, in its own `.Designer.cs`. File > New with the base `UserControl`, or the item
template's `--base UserControl`, creates one.

The project's user controls with a `.Designer.cs` are listed in the toolbox group **Project**, unless
`[DesignerCategory]` names another. `ProjectCatalog.Read` returns their designer files beside the
catalog. On another form a user control shows its own design. The scene replays its
`InitializeComponent` inside it, at its designed size first, so the size the form gives it anchors
its controls as at run time. Nothing of the project's code runs. The rules:

- The user control is one component. A click on any of its controls selects it, its controls are not
  in the outline, and nothing can be dropped into it.
- A dropped one comes at its designed size.
- Its own public properties with setters of types the toolkit uses (`Caption`) are in the grid. Their
  values are written to the file, but they do not change the picture: that would take running its code.
  Its public events are in the events tab.
- User controls inside user controls are replayed too, up to `DesignScene.MaxNesting` (8) levels. One
  that contains itself, directly or through others, is a placeholder that says `contains itself`.
- When a user control's `.Designer.cs` changes on disk, for instance saved from another designer
  window, every form open with it shows the new design within a second (`DesignUserControls`,
  `DesignSurface.RefreshUserControls`). A file that does not parse shows the plain user control.
- A user control created with File > New joins its project's toolbox at once.

![A form with two AddressBox user controls on GTK, each showing its own Street and City fields; the wider one stretches its anchored boxes, and the grid shows its own Caption](screenshots/designer-usercontrol-gtk.png)

### The smoke run

`nativeforms-designer --smoke` starts the app on the display and drives one round trip. It creates a
form in a temporary folder, checks that it renders and that the toolbox is filled, adds a `Button`
from the toolbox, saves, reopens the file to find the button, and exits. Any failed step, or a
minute's timeout, exits with 1. `nativeforms-designer MyForm.cs --smoke` does the same with a copy of
that form, and leaves the original untouched. CI runs both under Xvfb after the demo's autopilot.

### Icons

The designer's icons are its own, pre-rendered PNGs embedded in the tool, so they look the same on
every platform. Each has a semantic name (`Save`, `Undo`, `AlignLeft`, `Event`, `Binding`, `Method`,
`Table`…) and comes in 16, 20, 24, 32 and 48 px. An image list built from them carries the larger
renders as per-DPI variants, so 125-300 % displays and Retina get crisp icons.

- **Command and toolbox icons** are [Fluent UI System Icons](https://github.com/microsoft/fluentui-system-icons)
  (MIT), Regular style. They are monochrome template images that paint in the theme's text colour
  (selection and disabled colours in those states), so they follow light, dark and high-contrast themes.
- **Colour accents** for the welcome page, empty states and the like are
  [Fluent Emoji](https://github.com/microsoft/fluentui-emoji) (MIT), Flat style, in full colour.
- **Country flags** come from the `Hawkynt.NativeForms.Flags` package (flag-icons, MIT).

The designer does not use the system's emoji font for its own chrome. It differs between platforms,
Linux may have no colour emoji font, and Windows has no country flags. Emoji typed into a `Text`
property still go through the toolkit's colour-emoji path, so the surface shows them as the app will.

A toolbox type shows its `[DesignerIcon("Key")]` icon when the set has that key. Otherwise it shows
the icon for its name, or the one for its nearest toolkit base (a grid derived from `DataGridView`
shows `Table`), or else `Component`.

`NativeForms.Designer/Icons/icons.txt` lists every icon with its source and asset name.
`Icons/rasterize.sh` (needs curl, rsvg-convert and ImageMagick) renders them from pinned commits of
both repositories; the build only embeds the committed PNGs. The licences ship in the tool package as
`THIRD-PARTY-NOTICE.FluentUI.txt` and `THIRD-PARTY-NOTICE.FluentEmoji.txt`.

## The file convention

A designed form is a `partial` type split across two files, as in Windows Forms:

| File | Holds | Who writes it |
|---|---|---|
| `MyForm.Designer.cs` | the component fields, `components` (`IContainer`), `private void InitializeComponent()` and the standard `Dispose(bool)` | the designer |
| `MyForm.cs` | constructors, event handlers, everything else | you; the designer only ever inserts into it |

`MyForm.Designer.cs` is the single source of truth: there is no separate layout file. The designer
**never constructs your type**. It reads `InitializeComponent` as syntax and replays it onto
design-time instances of the toolkit base (`Form` or `UserControl`). So generic forms
(`partial class Picker<T> : Form where T : class, new()`) and forms with only private or parametrized
constructors work, where the Windows Forms designer fails on them.

## The project

`NativeForms.Design` (assembly `Hawkynt.NativeForms.Design`) uses Roslyn and runs on the tool side
only. It references Core, but Core and apps never reference it, so Roslyn never reaches a shipped app,
and it does not have to be trim or NativeAOT safe. It is not packed on its own; the designer app ships
it.

```csharp
var doc = DesignDocument.Parse(File.ReadAllText("MainForm.Designer.cs"));
if (doc.HasErrors) { /* doc.Diagnostics: id, message, 1-based line and column */ }

doc.SetProperty("okButton", "Text", DesignValue.String("Save"));
doc.AddComponent("remember", "CheckBox", parent: "optionsPanel");
doc.SetProperty("remember", "Location", DesignValue.Point(12, 40));
doc.AddEventHandler("remember", "CheckedChanged", "remember_CheckedChanged");
doc.RemoveComponent("legacyLabel");

File.WriteAllText("MainForm.Designer.cs", doc.Write());
```

`DesignDocument.Create("MainForm", "Form", "MyApp")` starts a new file. `DesignDocument.RootName`
(`"this"`) names the form itself in every editing method.

## What the model reads

Each statement of `InitializeComponent` becomes a `DesignStatement` with a `Kind`:

| Kind | Shape |
|---|---|
| `Creation` | `this.x = new T(args);` on a declared field. The type must be written out, not generic, and without an initializer |
| `ContainerCreation` | `this.components = new Container();` |
| `Property` | `this.x.P = value;`, `this.x.A.B = value;`, `this.P = value;` with a readable value (below) |
| `Event` | `this.x.Click += this.Handler;` or `+= new EventHandler(this.Handler);` |
| `ControlsAdd` / `ControlsAddRange` | `Controls.Add(this.y)`, `Controls.AddRange(new Control[] { ... })` or `([...])` |
| `ItemsAdd` / `ItemsAddRange` | `Items.Add(item)`, `Items.AddRange(new object[] { ... })` |
| `ComponentsAdd` | `this.components.Add(this.x);` |
| `Layout` | `SuspendLayout()`, `ResumeLayout(...)`, `PerformLayout()` |
| `Extender` | `this.toolTip1.SetToolTip(this.button1, "Saves");`: an [extender property](#extender-properties) the provider's catalogued type declares, with a readable value; the control may be `this` |
| `Opaque` | UI initialization outside the subset (it touches a component): `this.button1.Text = Strings.Ok;`, `this.grid.Columns.Add(MakeColumn());`, a lambda handler, a loop over a component, an object created in a local variable that ends up in a component, with the calls on it (`series1.Points.Add(point1);`) |
| `Foreign` | a statement that touches no component: `LoadSettings();`, `_cache = new();`, logging. A save [moves it](#moving-code-out-of-the-designer-file-on-save) to `MyForm.cs` |
| `ComponentsInitialized` | `this.OnComponentsInitialized();`, the call that runs the moved statements |

Readable values (`DesignValueKind`) are literals, `null`, enum members (including `|` flags and the
casts Windows Forms writes around them), `Color.Name` / `SystemColors.Name` / `Color.FromArgb(...)`,
`new Point/PointF/Size/SizeF/Rectangle/Padding/Font(...)` with constant arguments, `new float[] { ... }`,
gradients (`new LinearGradientFill(...)`, `new RadialGradientFill(...)`), and references to
other components (`this.AcceptButton = this.okButton;`).

`DockStyle.Fill` and `Strings.Ok` have the same syntax. `Parse` therefore takes an optional
`isEnumType` callback. Without one, it asks the generated toolkit catalog
(`ToolkitCatalog.IsEnumType`, [below](#the-design-time-catalog)), so the list of enums is never kept by
hand. Pass `DesignerCatalog.Combine(...).IsEnumType` to include third-party enums. An assignment whose value is
not readable is `Opaque`: it is kept and shown, but `SetProperty`/`RemoveProperty` on that property
throw (it is read-only).

Names are kept unescaped (`class`, `knöpfchen`). Keywords are written escaped (`this.@class`).

### Extender properties

A provider component gives the controls beside it a property it stores itself: `ToolTip` gives every
control a `ToolTip`, `ErrorProvider` an `Error`, `IconAlignment` and `IconPadding`, `HelpProvider` a
`HelpString`, `HelpKeyword`, `HelpNavigator` and `ShowHelp`. The code is a call on the provider,
`this.toolTip1.SetToolTip(this.button1, "Saves");`. Such a call is an `Extender` statement when the
provider's type declares the property in the catalog ([below](#the-design-time-catalog)); the statement's
`Target` is the provider, `Member` the property and `Arguments[0]` the control.
`DesignComponent.ExtenderProperties` lists the values set on a control (`DisplayName` is
`ToolTip on toolTip1`, as Visual Studio shows it), and `DesignDocument.ExtenderProperties` all of them.

`SetExtenderProperty(provider, property, control, value)` replaces only the value of an existing call, or
writes a new one at the end of the control's block, which comes after every creation, as Visual Studio
orders it. `RemoveExtenderProperty` removes the call. Removing the provider removes its calls; removing a
control removes the calls that extend it. A call with a value outside the readable subset, or on a method
the provider does not declare as an extender, stays `Opaque`. Only the toolkit catalog's providers are
recognized when parsing; a third-party provider's calls stay `Opaque`.

The type header (`DesignTypeHeader`) is copied verbatim: name, type parameters, constraints,
modifiers, attributes, base type, namespace and containing types. `RootType` maps the base list to
`Form` or `UserControl`. A `.Designer.cs` usually has no base list, because `MyForm.cs` declares the base.
Read it with `CodeBehind.RootType(codeBehindText, header)` and pass it to
`DesignDocument.Parse(text, rootType: ...)`; without one the type is a `Form`. A `DesignHistory` keeps the
root type of the document it starts with, so undo and redo do not turn a user control into a form.

## How it writes

A parsed file is never regenerated. `Write()` applies minimal text edits to the original text:

- An unedited document comes back **byte for byte**: LF or CRLF, BOM, odd spacing, comments,
  `#region`s, blank lines.
- A changed property replaces **only its value expression**. Spacing and trailing comments on the line
  stay.
- A new property or event goes at the end of its component's block. A component without a block gets
  a new one with a `// name` banner, just before the form's block.
- An added control inserts exactly its creation (after the last creation), its `Controls.Add` (in the
  parent's block) and its field (after the last component field).
- A removed component takes with it every statement that targets it, adds it or references it as a
  value, plus its banner and its field. Its children go too. In an `AddRange`, only its element is cut.
- New statements follow the file's style: `this.`-qualified or not, and its indentation.
- A file without `InitializeComponent` gets one, with the `SuspendLayout`/`ResumeLayout` pair, on the
  first edit, at the end of the class and in the class's brace style.

A new document (`Create`) is written whole, in canonical Windows Forms order: creations,
`SuspendLayout`, per-component blocks with `// name` banners, the form's block, `ResumeLayout`, then
the fields.

A document with errors (`HasErrors`: syntax errors, no class, an expression-bodied
`InitializeComponent`) refuses to `Write()` and editing throws `InvalidOperationException`. A save
never guesses.

## Moving code out of the designer file on save

The designer owns only the component fields, `components`, `InitializeComponent` and the standard
`Dispose(bool)`. Everything else in `MyForm.Designer.cs` moves to `MyForm.cs` on save
(`DesignRelocation.Relocate`, or `DesignHistory.Relocate()`, which the app calls before it writes):

| What | Where it goes |
|---|---|
| A foreign member: a method, a non-component field, a property, an event, a constructor, a nested type, ... | `MyForm.cs`, as written, with the comments right above it. A `#region` whose members all move goes whole. |
| A customized `Dispose(bool)`: anything but the `if (disposing && components != null) components.Dispose(); base.Dispose(disposing);` pattern (in its usual spellings, including the nested `if (disposing) { if (components != null) ... }` of Visual Studio .NET 2003 and SharpDevelop) | `MyForm.cs`, whole. The designer never writes a `Dispose` of its own. |
| A `Foreign` statement of `InitializeComponent` (`LoadSettings();`, `_cache = new();`) | `partial void OnComponentsInitialized()` in `MyForm.cs`, in order, after what an earlier save put there. |

For moved statements, `.Designer.cs` declares `partial void OnComponentsInitialized();` after
`InitializeComponent` and calls it as the method's last statement. Moved statements keep their order
among themselves. They now run after the UI initialization, which they do not touch. Statements the
designer adds later go before that call.

```csharp
// MyForm.Designer.cs after the save
        this.ResumeLayout(false);
        this.OnComponentsInitialized();
    }

    partial void OnComponentsInitialized();

// MyForm.cs
    partial void OnComponentsInitialized()
    {
        LoadSettings();
    }
```

- **Byte-preserving.** Both files get text edits only. The moved lines leave `.Designer.cs` and nothing
  else in it changes. `MyForm.cs` gets insertions at the end of the type's first part. The moved text
  takes that file's indentation and line endings. A multi-line string inside it stays exactly as it
  was. The using directives of `.Designer.cs` that `MyForm.cs` lacks are added to it.
- **A missing part or file.** When `MyForm.cs` has no part of the type, one with the identical header
  is appended (namespace, containing types, modifiers, type parameters and constraints). When the file
  does not exist, it is created.
- **Undo and idempotence.** The move is one undo step, *Move code to the code-behind*, over both files.
  A second save moves nothing.
- **The save report.** `DesignRelocationResult.Entries` lists every move, and `Summary("MyForm.cs")`
  puts it on one line, which the app shows on its status line:
  `Saved MyForm.Designer.cs. Moved to MyForm.cs: method LoadSettings(), field _count, 1 statement into OnComponentsInitialized().`
- **What stays, and why** (`Kept` entries, also in the report):
  - a member `MyForm.cs` already declares;
  - a field declaration that mixes components and other fields;
  - a statement that shares a local variable with one that stays;
  - a `return`, `goto`, label or `yield`, since moving it would change the control flow.

  Nothing moves at all when the class uses `#if`, when `MyForm.cs` has syntax errors or another
  file-scoped namespace, or when the result would not parse.

## The design-time catalog

The designer must know which types it can create and which members it can show and write, without
reflection. A source generator in `NativeForms.Generators` produces that knowledge at compile time as a
`DesignerCatalog` (`Hawkynt.NativeForms.ComponentModel`):

```csharp
var catalog = ToolkitCatalog.Catalog;              // the toolkit's own controls and components
foreach (var type in catalog.Toolbox)              // name, Category, IconKey, Factory
  Console.WriteLine($"{type.Category}: {type.Name}");

var button = catalog.Find("Button")!;              // simple, full or global:: name
var control = button.CreateInstance();
var text = button.FindProperty("Text")!;           // PropertyType, Category, Description
text.SetValue(control, "Save");
bool write = button.ShouldSerialize(control, text); // true: differs from the default
var click = button.FindEvent("Click")!;            // HandlerType, ArgumentsTypeName
```

What it lists:

- **Types**: every public, non-abstract, non-generic `Control` or `Component` with a public
  parameterless constructor. Internal, abstract, generic and `[Obsolete]` types and types that need
  constructor arguments are left out. `Toolbox` is the catalogued types minus those marked
  `[DesignerBrowsable(false)]`. `Form` is such a type: it is the root of a design, not something you
  drop onto one.
- **Properties**: public instance properties with a public getter and a public, non-`init` setter,
  inherited ones included. Read-only, indexer, static, delegate-typed, `[Obsolete]` and hidden
  properties are left out.
  The most derived declaration decides, so an override or a `new` redeclaration can hide a base member.
- **Events**: public instance events, inherited ones included, with the delegate type and the name of
  the event-arguments type (for writing a handler stub).
- **Enums**: every public enum of the catalogued assemblies plus every enum a catalogued property uses
  (`IsEnumType`, which the code model uses).
- **Extender properties**: for a provider marked `[DesignerProvideProperty("ToolTip", typeof(Control))]`,
  the property its public `GetToolTip(Control)` and `SetToolTip(Control, value)` read and write
  (`DesignerTypeInfo.Extenders`, `FindExtender`): name, value type, extended type (`CanExtend`), getter and
  setter delegates, category, and the setter's description. The default on a control is what a fresh
  provider reports for a fresh control (`GetExtenderDefault`). A declaration without a matching pair is
  warned about (`NFG012`) and left out.
- **Parts** (`Parts`, `FindPart`): the objects a control is built from that are no components themselves, like the series
  and axes of a chart. `Parts = [typeof(ChartElement)]` on the attribute names their base types. A part has its factory,
  its settable properties and its `Members`: the read-only properties that lead to another part or to a collection of
  parts, with a delegate to add to it. The toolbox does not offer parts.

Each property has a getter and a setter delegate, its category, and its description: the `<summary>`
of its XML documentation as plain text. A property is **serialized** exactly when its value differs from
its **default**. The default is the `[DesignerDefault]` value when there is one. Otherwise it is the
value a freshly constructed instance of the designed type reports (one shared prototype per type, so
`Button` and `Label` each get their own default `Size`).

`DateTimePicker.Value` starts at the construction instant, so a fresh picker always counts as changed.
Windows Forms handles that with a `ShouldSerializeValue` method. The catalog has no such hook yet.

### Custom controls in the designer

Your own controls get the same catalog. The generator ships inside the `Hawkynt.NativeForms` package,
so referencing the package is enough. Opt in with one declaration in the control library:

```csharp
using Hawkynt.NativeForms.ComponentModel;

[GenerateDesignerCatalog]               // catalogue this assembly
public static partial class GaugeCatalog;
```

The class gets a generated `public static DesignerCatalog Catalog`. Without arguments it catalogues
its own assembly. `[GenerateDesignerCatalog(typeof(Gauge), typeof(Dial))]` catalogues the assemblies
those types live in instead, so a designer build can catalogue libraries that did not opt in
themselves. The designer merges catalogs with
`DesignerCatalog.Combine(ToolkitCatalog.Catalog, GaugeCatalog.Catalog)`, where the first one wins on a
duplicate type and a simple name that two catalogs share resolves only by its full name. A type the
designer has no catalog for still round-trips through the code model; the design surface shows it as
a labelled placeholder box.

Shape what the designer shows with five attributes. They are metadata only, so trimming removes them
from an app that never builds a catalog:

```csharp
[DesignerCategory("Gauges")]                     // toolbox group; default Controls or Components
[DesignerIcon("Progress")]                       // toolbox icon; default the type name
[DesignerDefaultEvent("ValueChanged")]           // the event a double-click handles; default Click
public class Gauge : OwnerDrawnControl {
  /// <summary>The needle position.</summary>    // becomes the property's description
  [DesignerCategory("Behavior")]                 // property-grid category; default Misc
  public int Value { get; set; }

  [DesignerDefault(100)]                         // not written while it is 100
  public int Maximum { get; set; } = 100;

  [DesignerBrowsable(false)]                     // hidden from the designer
  public IntPtr NativeCookie { get; set; }
}
```

`[DesignerBrowsable(false)]` on a class keeps it out of the toolbox. On a property or event it hides
the member. An override inherits the attributes of the member it overrides unless it sets its own.
The generator reports:

| Id | Severity | When |
|---|---|---|
| `NFG010` | error | `[GenerateDesignerCatalog]` is on a nested or non-`partial` class |
| `NFG011` | warning | a `[DesignerDefault]` value is not a value of the property's type (`"ten"` on an `int`, `null` on a non-nullable value type); the default then comes from a fresh instance |

A `[DesignerDefault]` number widens or narrows to the property's type, so `[DesignerDefault(0)]` on a
`double` compares as `0.0`.

**Descriptions from referenced assemblies.** The compiler loads the XML documentation of your own
source but not that of a referenced assembly. To describe the members of a library you catalogue by
`typeof`, pass its documentation file to the generator as an `AdditionalFiles` item. Any `.xml`
documentation file there is read. `NativeForms.Design.csproj` does this for the toolkit's own
`Hawkynt.NativeForms.xml`.

**No reflection, no cost.** The catalog is plain generated code: `new Button()` factories, property
accessor lambdas and `typeof` constants, with no `System.Reflection` (a generator test checks the
emitted code for it). Nothing is generated until a class opts in, so an app that never builds a
catalog pays nothing. The model types are trimmed away when unused, and `Control` gains no fields.

## The design surface

The surface edits a document through the catalog. Every change is a command of the
[command layer](#the-command-layer), one `DesignHistory` step, so the file stays the single source of
truth:

```csharp
var history = new DesignHistory(DesignDocument.Parse(text));    // undo/redo over the document
var surface = new DesignSurface(history, ToolkitCatalog.Catalog);
var view = new DesignSurfaceView(surface);                       // the control a designer window hosts

surface.Drop("Button", new Point(60, 65));                       // button1, in panel1 when it lies there
surface.KeyDown(Keys.Right, KeyModifiers.None);                  // button1.Location.X + 1
surface.Undo();                                                  // and back, byte for byte
File.WriteAllText(path, history.Document.Write());
```

The parts, all testable without a display:

| Type | Does |
|---|---|
| `DesignHistory` | Runs commands on the document and keeps the file text before and after each one. Undo and redo re-read that text, so they are exact to the byte and replace `Document`. Commands with the same merge key fold into one step. A command that changes nothing records nothing. A command that throws leaves the document as it was. |
| `DesignScene` | The live picture: real toolkit controls created by the catalog, under a `Panel` standing in for the form's client area (`ClientSize`, else `Size`, else 300×300). The toolkit's Dock/Anchor engine lays them out. Event handlers are never wired, so clicks, focus and timers do nothing. `Visible = false` is not replayed, because the designer shows hidden controls. Values outside the readable subset (opaque code) keep their defaults. Unknown types show as a `DesignPlaceholder`. A chart shows what its code builds, see [below](#charts-on-the-surface). Components without a parent are listed in `Tray`. Hit-testing, bounds and drop containers work in surface coordinates, with the origin at the form's top-left. |
| `DesignValueConverter` | Turns a `DesignValue` back into an object: literals, enums (flags and casts included), `Color`/`SystemColors`/`FromArgb`, `Point`/`Size`/`Rectangle`/`Padding`/`…F`, `new Font(family, size[, style])`, `new float[] { … }`, `LinearGradientFill`/`RadialGradientFill` with their stops, and component references. |
| `DesignSelection` | The selected names. The first is the primary; the form is only ever selected alone. |
| `DesignGeometry` | The 8 grips (7 px), which grips the dock allows, resize maths with a minimum size, and grid steps. |
| `SnapEngine` | Pulls moving edges within 4 px onto sibling and container edges, ruler guides, sibling text baselines and the recommended spacing (the facing margins of two siblings; the container's padding plus the control's margin), and reports each snap line with its kind and, for spacing, the distance. |
| `DesignBaseline` | Where a control's line of text sits, from its font size and vertical text alignment (ascent 0.905 em, descent 0.212 em), so baselines line up the same way on every backend. |
| `DesignNames` | The first free `button1`, `button2`, … for a type. |
| `DesignSurface` | Pointer and key input, drags, drops, deletion, undo and redo. It raises `SceneChanged` and `AdornersChanged`. |
| `DesignSurfaceView` | The thin host: the live form at `FormOffset`, the adorners as small opaque controls over it (so they draw over native widgets on every backend), and the tray below. It routes the input of every child to the surface. At a `Zoom` other than 100% (25% to 400%) it shows the form as a picture painted through the renderer's path, every control at its real size times the zoom, and maps pointer input back through the zoom: hit-testing, drags and nudges stay in design pixels, and grips keep their size on screen. It scrolls itself (`ScrollOffset`), draws the guides and, with `ShowGrid`, grid dots. |
| `DesignRulerFrame` | The view between two rulers and two scroll bars; turns ruler drags into guides. |

The scene is rebuilt from the document after every change. While a drag is in progress, only the live
controls move. The document is written once, on release.

### Charts on the surface

A chart shows the areas, axes, legends, titles, series, points, strip lines, labels and annotations that
`InitializeComponent` builds for it (#1169), as the Windows Forms designer writes them:

```csharp
ChartSeries series1 = new ChartSeries();
series1.Points.Add(new ChartPoint(1, 70));
series1.Color = Color.Red;
this.chart1.XAxis.MajorGrid.LineColor = Color.Silver;
this.chart1.Series.Add(series1);
```

The surface reads these statements in their order and runs nothing of the project:

| Read | Left out |
|---|---|
| `new` of a chart type of the toolkit, in a local variable, a field or an argument | types of the project, also ones derived from a chart type |
| properties, also through a path (`XAxis.LabelStyle.Font`) or an element (`Series["East"]`, `Series[0]`) | event handlers |
| `Add`, `AddRange` and `Clear` of the chart's collections, `AddXY` and `AddY` of the points | every other method, `DataBind` and data sources among them |
| constants: numbers, texts, enums, colours, fonts, sizes, arrays of numbers and colours | variables, fields, resources, calls, `if`, loops |

What is left out keeps its default and the rest is drawn. If it concerns the chart, a line at its lower left says
*Some of this chart is only known at run time.* That line is on the surface only, not in the file or the running app.

### Named constants on the surface

A value can name a constant of the project (#1192), alone or as an argument:

```csharp
this.save.BackColor = AppResources.Accent;
this.save.Size = new Size(AppResources.Wide, 30);
```

The designer reads the constant from the project's source and runs nothing. It takes `const` and `static readonly` fields of
any class, by class name or in full (`global::Store.AppResources.Accent`), whose value is a literal, a colour, a size, a distance, a
font or another such constant.

- The surface shows the value. The property grid shows it too, and its description starts with *From AppResources.Accent.*
- Typing the value it has keeps the constant. Another value replaces the constant on the selected controls only; to change it
  for all, change the constant in the code.
- When a file with a constant changes on disk, the form shows the new value as soon as the designer gets the focus.
- A field that a method, a calculation or a static constructor sets, one that refers to itself, or one that two classes of
  the same name have is not read: the property keeps its default on the surface, without an error, and the grid shows the
  code, read-only. The file does not change.

### Align and distribute

On **Home**, choose **Align to** before clicking an edge or centre. **Primary** keeps the
control with the thicker frame fixed. **Selection** uses the group's bounding box. **Parent**
uses the container's display area inside its padding, even for one selected control. **Form**
uses the entire form's client area. A nested control keeps its parent, so check that the new
position fits inside that container.
For example, select a button, choose **Parent**, then **Centers** to centre it horizontally.

Select at least three controls for **Distribute**. Horizontal and Vertical space the centres
evenly. Use the gap commands when controls have different sizes and the clear space between
them should match. Both operations keep the first and last controls in place.

**Swap positions** exchanges the top left corners of two controls without resizing them.
**Pack row** and **Pack column** close gaps along one axis while respecting facing margins.
The first control stays put. Each control keeps its position on the other axis.

**Mirror left/right** and **Mirror top/bottom** reflect positions within the selection.
To change the direction of an entire stack, select a `FlowLayoutPanel` and use **Reverse flow**.
The panel starts from the opposite edge and keeps its child collection and tab order intact.
**Rotate 90°** rotates control rectangles
clockwise, swaps width and height and keeps the group's top left corner fixed. Text stays upright.
These commands act on movable siblings in the primary control's container. Docking and flow or
table layout keep control of the positions they manage. Each arrangement takes one undo step.

### Mouse and keyboard

| Input | Effect |
|---|---|
| Click | Selects the control under the pointer. On the form's empty area, selects the form. |
| Shift+click / Ctrl+click | Adds to the selection (as primary) / toggles a control in or out of it. |
| Drag a control | Moves the selection, one undo step. Docked controls stay. The children of a selected container move with it. The drag starts after 3 px. |
| Shift+drag / Ctrl+drag | Restrict movement to the dominant axis / bypass snapping for this drag. Combine both to move freely on one axis. |
| Drag onto a dock target | While one control moves, five targets (Top, Left, Fill, Right, Bottom) sit at the centre of its container. Over a target the control stays put and a teal frame shows where docking puts it; releasing there sets `Dock`, one undo step. Ctrl+drag hides the targets. |
| Drag the container glyph | Moves a selected container (the square above its top-left corner). |
| Drag a grip | Resizes. Disabled grips (hollow) would fight the dock: none for `Fill`, only the free edge for an edge dock. The form has its right, bottom and corner grips, and writes `ClientSize` (or `Size` when the file uses only that). |
| Shift+resize / Ctrl+resize | Preserve the aspect ratio / resize around the centre of an undocked control. Combine both for proportional scaling around the centre. |
| Drag on the form's empty area | Rubber band: selects the form's controls it touches. |
| Arrows / Ctrl+arrows | Move by 1 px / to the next grid line. A run of presses is one undo step. |
| Shift+arrows | Move by a full grid cell, keeping the offset from the grid. For the form or an entirely docked selection this still resizes by 1 px. |
| Alt+arrows / Ctrl+Shift+arrows | Resize at the right or bottom edge, by 1 px / to the next grid line. |
| Tab / Shift+Tab | Cycle through controls on the surface in tab index order, forward or backward. Ctrl+Tab stays available to the host. |
| Alt+hover | With a control selected, shows its distances to the component under the pointer (the gap on each axis where they are apart, the edge offsets where they overlap or nest) and to its container's padded client area. Releasing Alt, moving without it or leaving the form hides them. |
| Double-click a distance | Opens a box for the exact distance; Enter moves the primary selection so the distance matches, as one undo step, and Escape cancels. Docked controls do not move. |
| Delete | Removes the selection and its children. |
| Escape | Cancels a drag in progress, otherwise selects the container of the primary selection. |
| Ctrl+Z / Ctrl+Y, Ctrl+Shift+Z | Undo / redo. |
| Toolbox drop | `Drop(type, point)`, or drag a `DesignerTypeInfo` or a type name onto the view. The control gets a unique name and goes into the deepest container under the point: the form, a `Panel` (tab pages, flow and table panels) or a `GroupBox`. It is created with its `Location`, `Name` and `Size` (its own default, or 75×23 when it has none). A non-visual type goes to the tray. |

### Smart guides

On **Layout**, choose **Snap lines**, **Snap to grid** (8 × 8 by default) or **No snapping**.
With snap lines active, switch parent edges, control edges, centres, text baselines, spacing and
ruler guides on or off independently. **Spacing** uses margins and container padding. **Equal gaps**
repeats any gap between neighbours in the moved control's row or column next to its nearest neighbour,
or places it midway between two; once it matches, every neighbouring pair of the row that keeps the same
gap shows its distance arrow, so a whole row reads as evenly spaced at a glance. **Equal sizes** matches a sibling's width or height as you resize. The labels show distances
in design pixels.

Use **Tolerance** to change how close the pointer must get. At the default 4 px a guide attracts
within 4 px and lets go beyond 6 px. This prevents a drag from jumping between close targets.
Choose 0 px for exact matches only. Hold Ctrl while moving to bypass snapping for that drag.

The window enables all `SnapFeatures` initially. A standalone `DesignSurface` starts with
`SnapFeatures.Basic` (edges and guides). Both also support `SnapBaselines` and `SnapSpacing`.
Edges and spacing use blue lines, baselines magenta and ruler guides teal. If opaque code writes a
property, the surface refuses the edit and `LastError` explains why.

### Tab order

`DesignTabOrder` decides which components take part (tab stops, labels, whose access key moves the
focus to the control after them, and containers holding any of these) and in what order. The surface
writes the order as `TabIndex`, one undo step per pass:

| Command | Effect |
|---|---|
| `AutoTabOrder()` (Layout > Automatic) | Numbers every container in reading order: rows by vertical overlap (half the smaller height), then left to right, or right to left where `RightToLeft` is `Yes`, inherited from the parents. A container is one stop, and its contents are numbered from 0. |
| `AutoTabOrderAfter(name)` (Layout > After selection) | Keeps the order of the selected control's siblings up to and including it, and numbers the rest after it in reading order. |
| `TabOrderMode` (Layout > Set by clicking) | Badges show each component's nested number (`4.1`: the second stop in the container whose `TabIndex` is 4). Each click puts the clicked control next in its container: the clicked ones first, in click order, then the others as they were. Clicks of one session are one undo step. Esc or the ribbon button ends it. Clicks don't select. |

On GTK a click on a native button or text box does not reach the designer (selection works the same
way), so click its badge instead.

The rule `NFD1002` reports two controls with the same access key, with a fix that moves the later one to a free
letter ([rules](designer-rules.md#nfd1002-access-key-used-twice)).

![Tab order on GTK: Automatic numbered the form, then Copy quote and Reset were clicked in that order](screenshots/designer-taborder-gtk.png)

Not yet: the order does not set `TabStop`, and there is no command-layer (MCP) command for it.

## Property grid, events and outline

The inspector and the outline work on a surface, and through it on the same `DesignHistory`. Give the
history the text of `MyForm.cs` too, because handler stubs and renames change that file:

```csharp
var history = new DesignHistory(DesignDocument.Parse(designerText), codeBehind: File.Exists(codePath) ? File.ReadAllText(codePath) : null);
var surface = new DesignSurface(history, ToolkitCatalog.Catalog);
var inspector = new DesignInspector(surface);
var outline = new DesignOutline(surface);

surface.Selection.Set("button1");
inspector.SetValue("Text", "Save");          // this.button1.Text = "Save";
inspector.Rename("saveButton");              // .Designer.cs and MyForm.cs
inspector.CreateDefaultHandler();            // saveButton_Click: stub in MyForm.cs, wiring in .Designer.cs
outline.Reparent("saveButton", "panel1");    // this.panel1.Controls.Add(this.saveButton);

File.WriteAllText(designerPath, history.Text);
if (history.CodeBehind is { } code)
  File.WriteAllText(codePath, code);
```

Every change is one command on the history, so one undo reverts it in both files, byte for byte.
`DesignHistory.Execute(description, (document, code) => newCode)` runs a command on both files;
`Replace(description, designerText, code)` swaps both texts (a rename does that).

| Type | Does |
|---|---|
| `DesignInspector` | `PropertyRows` and `EventRows` for the selection, as toolkit `PropertyGridRow`s, rebuilt on every selection or document change (`RowsChanged`). Commands: `SetValue`, `Reset`, `CanReset`, `Rename`, `WireHandler`, `CreateDefaultHandler`, `CompatibleHandlers`, `DefaultHandlerName`. A refused command returns `false` and says why in `LastError`; a row's `Set` throws it instead, so the grid shows it as the row's error. |
| `DesignOutline` | `Root` (the form and its controls, nested) and `Tray` (components outside the control tree). `CanReparent` and `Reparent` move a control into a container. |
| `CodeBehind` | Reads and edits `MyForm.cs` with Roslyn: `Methods`, `MemberNames`, `AddHandler`, `Rename`. |
| `DesignInspectorView` | The thin host: a `TabControl` with a Properties and an Events tab, each a `PropertyGrid`. A double-click on an event row creates or opens its handler and raises `HandlerActivated`. |
| `DesignOutlineView` | A `TreeView` of the outline. Its selection follows the surface's and the other way round; dragging a node onto a container (or beside a control in it) reparents through `DesignOutline`. |

`DesignSurfaceView.ComponentDoubleClick` tells the host that a component was double-clicked; the host
answers with `inspector.CreateDefaultHandler()`.

### The property grid

- **Rows.** `(Name)` comes first for a single component (read-only for the form, which shows its type's
  name). Then come the catalog's properties, with their category and description. For several selected
  components, only the properties they all have (same name and type) show, and a value shows only where
  all of them agree.
- **Values.** A component's value is what its `.Designer.cs` assigns, else the catalog's default. A
  property that opaque code assigns shows that code and is read-only.
- **Editors.** `bool` is a check box, `bool?` a tri-state, an enum a drop-down, a `[Flags]` enum a
  check-box flyout, `Color` the colour picker (`#RRGGBB`, `#RRGGBBAA` or a colour name), and a number a
  number field. `Point`, `Size`, `Rectangle` and `Padding` are text: `x, y`, `width, height`,
  `x, y, width, height`, and `all` or `left, top, right, bottom`. Other types are read-only for now.
- **Writing.** A value is written as the code the designer reads back: `DockStyle.Fill`,
  `AnchorStyles.Top | AnchorStyles.Right`, `Color.Red`, `Color.FromArgb(255, 0, 0)`, `new Point(5, 6)`,
  `new Padding(4)`, `1.5F`. A value equal to the component's default removes the assignment instead, as
  the Windows Forms designer keeps the file short. `Reset` removes it explicitly.
- **Extender properties.** Every provider on the form adds a row per property it gives the selected
  controls, named `ToolTip on toolTip1` and sorted in by name, for a multi-selection too. The provider
  itself and non-visual components get none. An edit writes `this.toolTip1.SetToolTip(this.button1, "…");`
  in the control's block (`extender.set`); the provider's default (an empty tip, `MiddleRight`) or `Reset`
  removes the call (`extender.reset`).
- **Rename.** `(Name)` renames the field, its uses in `InitializeComponent`, its `// name` banner and its
  `Name = "name"` literal, and its uses inside the designed type in `MyForm.cs`: `this.name`, a bare
  `name`, `nameof(name)`. A local, parameter, pattern or lambda variable of the same name shadows the
  field in its member, so that member is left alone, as are `other.name`, named arguments and
  object-initializer members. The project is not compiled, so this rename is syntactic. Handler names
  stay (`button1_Click` keeps its name). A name already used by a component, a member of the type or
  the type itself is refused.

### The events tab and handler stubs

Each event of a single selected component is a row with the wired method. Its drop-down offers an
empty entry (unwire), the type's compatible methods from both files, and the default handler name.
A method is compatible when it returns `void`, is not static or generic, and takes
`(object sender, TArgs e)`, where `TArgs` is the event's argument type or `EventArgs`. The types are
compared by name, since nothing is compiled.

A double-click on an event row, or on a component (its default event: the one its type names with
`[DesignerDefaultEvent]`, else `Load` for a form, `Tick`,
`CheckedChanged`, `SelectedIndexChanged`, `ValueChanged`, `TextChanged` for a text box, else `Click`),
opens the wired handler. When there is none, it creates one, as one undo step:

```csharp
// MyForm.Designer.cs, in button1's block
this.button1.Click += this.button1_Click;

// MyForm.cs, before the closing brace of the partial class
private void button1_Click(object? sender, EventArgs e)
{
}
```

- The name is `button1_Click`, or the type's name for the form (`MyForm_Load`). An existing compatible
  method of that name is wired, not duplicated. If another member has the name, the handler becomes
  `button1_Click_1`.
- The stub is the only edit outside `.Designer.cs`. It is inserted into the first part of the designed
  type in `MyForm.cs`, which is found by namespace, containing types, name and number of type parameters,
  so `MyForm<T>` and nested types work. It follows the file's indentation, line ending and brace style,
  and nothing else in the file changes. A brace style the project's `.editorconfig` sets
  (`csharp_new_line_before_open_brace`, read through `DesignerCommands.CodeStyle`) wins over the file's, so
  `none` gives `private void button1_Click(object? sender, EventArgs e) {`. The argument type is written by its simple name when the file
  imports its namespace, else in full.
- When `MyForm.cs` has no part of the type, one is appended inside the matching namespace. When the file
  does not exist yet, it is created. Either way the part repeats the header: namespace, containing
  types, modifiers, type parameters and constraints, plus the base type when `.Designer.cs` has none.
  A new file takes its braces, indentation (`indent_style`, `indent_size`) and line ending (`end_of_line`)
  from the `.editorconfig`, else Allman style with four spaces.

### The outline

The outline shows the form with its controls nested as they are contained, followed by the tray
components. Dragging a control onto a container (the form, a `Panel` or a `GroupBox`), or beside a
control inside one, moves it there with `DesignDocument.SetParent`. That edit moves only its
`Controls.Add` (or cuts its element out of an `AddRange`) and appends a `Controls.Add` to the new
parent's block. A control cannot go into itself or a descendant, and a tray component cannot be
reparented.

## The Roslyn workspace

The code view's language services (highlighting, completion, diagnostics, navigation and refactorings, epic
#282) work on a semantic model of the designed project, `DesignWorkspace` (#205):

```csharp
using var workspace = await DesignWorkspace.LoadAsync("App/App.csproj");
Console.WriteLine(workspace.Status);          // "App.csproj loaded with MSBuild 10.0.114 (.NET Core SDK) in 1.8 s."

workspace.Changed += (_, e) => view.BeginInvoke(() => Refresh(e.Files));   // raised on a pool thread
workspace.UpdateText("App/MyForm.cs", editor.Text);                         // on every edit, never saved

var snapshot = await workspace.GetSnapshotAsync("App/MyForm.cs");
var symbol = snapshot!.SemanticModel.GetSymbolInfo(node).Symbol;
```

- **MSBuild first.** `MSBuildLocator` finds Visual Studio's or the .NET SDK's MSBuild, and Roslyn's build
  host evaluates the project out of process. References, package references, analyzers, source generators
  (the toolkit's own catalog and bindable generators among them) and compiler settings are the build's.
  Only the project and the projects it references are loaded, never the rest of a solution. The project has
  to be restored (`dotnet restore`), as for any IDE.
- **Ad hoc without MSBuild.** Without an SDK, or when the evaluation fails, the workspace assembles the
  project itself: the `.cs` files below the project folder (skipping `bin`, `obj` and nested projects),
  the platform's reference assemblies, the compile assets and C# analyzers of the restored packages
  (`obj/project.assets.json`) and the toolkit. `IsReducedAccuracy` is set and `Status` says why and that
  some symbols may not resolve: conditions, imports and custom targets are not evaluated. A folder with no
  project loads the same way.
- **Unsaved text.** `UpdateText` pushes an open document's whole text on every edit and bumps `Version`;
  a `.cs` file the project does not have yet (a new `MyForm.cs`) is added. `Revert` drops the edit. The
  workspace never writes a file; saving stays the designer's.
- **Background compilation.** Each edit cancels the pending compilation and starts one after `Debounce`
  (250 ms). When it finishes, `Changed` reports the version and the files edited since the last one.
  Snapshots are computed on demand and always reflect the latest text; `WhenIdleAsync` waits for the
  pending compilation.

Roslyn's MEF host composes its services by reflection over Roslyn's own assemblies. That happens inside the
designer tool only. The no-reflection rule covers Core, the backends and apps, none of which reference
`NativeForms.Design`, and our own code stays reflection-free. The MSBuild packages are compile-time only:
the SDK's MSBuild is the one that runs.

## C# highlighting in the code view

`DesignCodeServices.Attach(editor, workspace, "App/MyForm.cs")` wires a `CodeTextBox` to the workspace's
language services for one file (#206 onwards); disposing it unhooks the editor. The highlighting has two
passes:

- **Lexical, at once.** `CSharpLexicalTokenizer` is the editor's `StatefulTokenizer`. Roslyn's lexer colours one
  line at a time: keywords and control keywords, literals, comments, documentation comments, directives and the
  contextual keywords that are keywords in practice (`var`, `async`, `await`, …). The state handed from line to
  line is the lexer mode left open: a `/* */` comment, a verbatim string, or a multi-line raw string with its
  quote count. Editing the middle of a raw string therefore keeps every line of it a string. Lines are cached
  by text and state, so a repaint does not lex them again. Re-colouring the visible lines after a keystroke in
  a 5 000-line file takes well under a frame. Strings and comments keep their `CodeTokenKind`, so bracket
  matching and folding still skip them.
- **Semantic, in the background.** The editor's `SemanticRangesSource` asks Roslyn's `Classifier` for the visible
  region of the document at the editor's version; the editor's text is pushed into the workspace first. It
  keeps what only the semantic model knows: classes, structs, interfaces, enums, delegates and type parameters,
  methods and extension methods, properties, events, fields, constants and enum members, locals, parameters,
  labels, namespaces, contextual keywords and excluded code. `var x = new Button();` colours `Button` as a
  class and `x` as a local.

`CSharpColorScheme` maps each Roslyn classification (`ClassificationTypeNames`) to a colour. It has a light and
a dark palette after Visual Studio's, and `CSharpColorScheme.For(editor.BackColor)` picks one. A classification
without a colour falls back to its family (XML documentation parts, regex and JSON inside strings, records,
overloaded operators), else to `Text`. Override a colour with `scheme[ClassificationTypeNames.LocalName] = …`,
then assign the scheme to `DesignCodeServices.Scheme` again to recolour.

## Completion in the code view

`DesignCodeServices` answers the editor's `CompletionSource` from Roslyn's `CompletionService` (#207):

- **When.** Ctrl+Space; the first letter of a word where Roslyn would complete (later letters refilter the
  same list, so a fast typist still gets one); and `.`, a space (after `new`, `override`, `partial`), `#`,
  `<`, `[` and `:` when Roslyn's `ShouldTriggerCompletion` agrees. A space after an ordinary word asks for
  nothing.
- **What.** Members after `.`, types, keywords, locals, `override` and `partial` members, and the types of
  namespaces not imported yet (their namespace is shown after the signature). Each item has the editor's
  glyph for its kind, its signature as the detail and the XML documentation summary in the strip below.
- **Matching.** The typed prefix ranks the list: exact, then prefix (case first), then camel-case humps
  (`AL` → `AppendLine`, `sb` → `StringBuilder`), then substring. Roslyn's own best match (`FilterItems`)
  leads its group, and an empty prefix keeps Roslyn's priority and sort order. The list holds 400 items and
  scrolls.
- **Commit.** Enter, Tab or a click accept. So does a commit character from Roslyn's rules (`.`, `(`, `;`,
  …), but never a space, and only for an item that matched by prefix or humps. Roslyn's `CompletionChange`
  is what gets applied: it can edit outside the word (`using System.Text;` at the top for an unimported
  type, the whole `protected override void OnLoad(EventArgs e) { base.OnLoad(e); }` for an override) and
  place the caret. It is applied as one undo step. The change is computed on the text the list was made for
  and carried over the letters typed since.

Without the workspace's MSBuild evaluation, documentation comes from the XML files that packages ship next
to their reference assemblies.

## Parameter info in the code view

`DesignCodeServices` answers the editor's `SignatureHelpSource` (#208), so typing `(` or `,`, Ctrl+Shift+Space,
and moving the caret inside an argument list show the overloads above the caret line. Roslyn's own
signature-help providers are internal, so this is built on its public semantic model:

- **Where.** The innermost argument list around the caret: a call (methods, extension methods, delegates),
  `new T(` and target-typed `new(`, `base(`/`this(`, an indexer's `[`, an attribute's `(`, and a generic
  name's `<` (its type parameters). After the closing parenthesis there is no help.
- **Which overloads.** All accessible ones that can take an argument at the caret's position (with
  `MessageBox.Show("a", ` the one-parameter overload is gone), fewest parameters first.
- **Which one is shown.** The overload the call already resolves to, else the one whose parameter types take
  most of the arguments typed so far, so `MessageBox.Show("a", ` picks `Show(string text, string caption)` and
  not an `owner` overload.
- **Which parameter is bold.** The one the caret's argument goes to: by position, by name for a named
  argument (`Place(top: 1, left: ` makes `left` current), the `params` one past the end.
- Labels read `DialogResult MessageBox.Show(string text, string caption)`, `Point(int x, int y)`,
  `int List<int>.this[int index]`, `Dictionary<TKey, TValue>`; each overload's XML summary and each
  parameter's `<param>` text show below it.

## Quick info in the code view

`DesignCodeServices` answers the editor's `QuickInfoSource` (#209) from Roslyn's `QuickInfoService`: resting
the pointer on a symbol, or Ctrl+K, I at the caret, shows

- its signature in the highlighting's colours: `event EventHandler? Control.Click`,
  `(local variable) int counter`, `(field) readonly Button MyForm.button1`. Roslyn writes an event like a
  property; the designer adds the `event` keyword;
- a rule, then the XML documentation summary and what Roslyn adds after it: returns, exceptions, type
  parameters, captured variables, nullability ("'x' is not null here"), each a word-wrapped paragraph.

Whitespace, comments and punctuation without a symbol show nothing.

## Live diagnostics

Open the code tab with F7. After a 250 ms pause in typing the designer checks the unsaved code
and designer file together. Compiler and analyzer messages for open tabs appear under **View →
Errors**, with a coloured underline and a gutter icon in the editor. Hover for the message.
Double-click a row or press Enter to select the affected text. A design rule takes you to the
component on the surface.

Choose **Errors**, **Warnings** or **Suggestions** to narrow the list. **Current document** follows
the active tab. The design surface shares its findings with the designer file. Closing a code tab
removes its compiler messages. Reopen it with Ctrl+Shift+T to check it again.

Use the code editor with trusted projects. Project evaluation, source generators and analyzers can
execute project-supplied code. The first check loads the project and may take longer. Without a
working SDK the [workspace](#the-roslyn-workspace) uses the references it can resolve locally.

## Rename

**In the code view** (#212), F2 or Ctrl+R, R on a symbol declared in the project starts an inline rename: its
occurrences in the file are edited together (the editor's linked edit). A type's constructors are among them.
While you type, an occurrence where the new name would mean another symbol (a field, a method, a local in
scope, a member of a base) or which is no identifier (`class`, `1st`) is outlined red. Enter commits, Escape
restores the old name. A commit with a red occurrence is refused and the old name comes back. Otherwise
Roslyn's `Renamer` computes the rename across the project: it is refused too when it leaves new compiler errors
(a duplicate member, a duplicate local), else the file gets the rest of Roslyn's change (comments and strings
with `RenameOptions.InComments`/`InStrings`, overloads with `Overloads`), and `Renamed` hands the host every
changed file. For a type, `FileRenames` offers `MyForm.cs` → `NewForm.cs` and `MyForm.Designer.cs` →
`NewForm.Designer.cs`.

In the designer, **Enter writes the affected files immediately**, including edits already made
in those buffers. The code view loads the project for rename, so open trusted projects only.
Renaming a form also moves matching resource files and updates explicit project items such as
`Compile` and `DependentUpon`. Ctrl+Z restores the original files and keeps prior unsaved edits
in the designer. Ctrl+Y reapplies the rename. Both directions check for changes on disk and
refuse to overwrite unrelated files. Review any custom build targets or paths computed from
MSBuild properties separately.

**Components.** `DesignComponentRenamer` connects this to the designer:

- `Apply(history, result, editor.Text)` takes a rename from the code view that renamed a component's field
  (`button1` → `okButton`): the designer file is renamed the designer's way (field, `InitializeComponent`,
  banner comments, `Name` value), the code-behind takes the editor's text, and the surface's component
  follows. One undo reverts both files.
- Set as `DesignerCommands.Renamer`, it makes `component.rename` (the `(Name)` row) semantic: the code-behind
  changes only where it means the field, so a parameter that happens to be called `button1` keeps its name,
  and a name the compiler would reject is refused. Without a renamer, or when the workspace does not find the
  field, the rename stays syntactic.

## Organize usings and formatting

`DesignCodeServices` has the commands a code view binds to its menu and keys (#218); each is one undo step
and does nothing if the text changed while Roslyn worked:

- `OrganizeUsingsAsync` removes the usings the compiler reports as unnecessary (CS8019, what Visual
  Studio's IDE0005 fix removes) and sorts the rest with Roslyn's `Formatter.OrganizeImportsAsync`: `System`
  first, unless `dotnet_sort_system_directives_first = false`. Documentation comments are parsed for this,
  so a using only a `<see cref="..."/>` needs stays. Global usings are left alone.
- `FormatDocumentAsync` and `FormatSelectionAsync` (the lines the selection touches) run Roslyn's formatter.
- `FormatOnType`: typing `;` formats the statement or member it ends, `}` the block, member or type it
  closes. `FormatOnPaste`: Ctrl+V and Shift+Insert format what was pasted. Both are off by default.

The settings are the project's `.editorconfig` files: MSBuild hands them to the workspace, and the ad-hoc
workspace reads them from the project folder up to the root (or the first `root = true`) when it loads.
With `csharp_new_line_before_open_brace = none` the formatter keeps braces on their line, as the designer's
own stubs then do (see the events tab above).

## The command layer

Every designer operation is a named command with a JSON schema for its arguments and its result. The
surface, the property grid, the events tab, the outline, save and the ribbon all run their edits
through it, and so can menus, tool servers and scripts. That gives one code path per operation, and
every change can be undone and previewed whoever made it.

```csharp
var session = DesignSession.Open(designerText, codeText, designerFileName: "MyForm.Designer.cs");  // no window
var commands = session.Commands;                                  // the surface's DesignerCommands

var preview = commands.Preview("property.set", """{ "component": "button1", "property": "Text", "value": "OK" }""");
Console.Write(preview.Diff);                                       // unified diff of every file it would touch
commands.Execute("property.set", """{ "component": "button1", "property": "Text", "value": "OK" }""");   // one undo step
commands.Execute("form.render", """{ "file": "MyForm.png", "scale": 2 }""");
var listing = commands.Describe();                                 // name, title, description, argument and result schemas
```

- **Validation.** Arguments are checked against the command's schema first. Then the planner checks
  what a schema cannot: that a component exists, that a value parses as the property's type. A
  failure throws `DesignerCommandException`, whose `Field` names the argument (`moves[1].x`,
  `components[0]`), and nothing changes.
- **Preview.** `Preview` dry-runs the edit on a copy of the document (`DesignHistory.DryRun`) and
  returns one `DesignerFileDiff` per file that would change. Each has both texts and a unified diff
  with three lines of context. Nothing is recorded.
- **Execute.** `Execute` takes one `DesignHistory` step and returns a `DesignerCommandResult`: whether
  the document changed, the result object and a .NET `Value` for in-process callers. A step the
  document refuses (a property written by code the designer cannot model) comes back with `Error`
  set and changes nothing. A merge key folds a run of steps (arrow-key nudges) into one. `Executed`
  is raised after every command.
- **Extending.** `Register` adds a `DesignerCommand`: a name, a title, a description, the two schemas
  (built with `DesignerSchema`, plain JSON Schema) and a planner that returns a `DesignerCommandPlan`
  (`Edit`, `Replace`, `Query` or `Custom`). The schemas are hand-written data, with no reflection.

The built-in commands:

| Command | Does | Used by |
|---|---|---|
| `component.add` | Adds a catalogued type: a control into a container (`parent`, default the form) at `x`, `y` with its own size, or `width`/`height`; a non-visual one to the tray. Unique name unless `name` is given; the new component is selected. Result: `name`. | toolbox drop and double-click |
| `component.remove` | Removes `components` (never the form) with their children. | Delete |
| `component.move` | Sets `Location` of each `moves[]` entry, as one step. | drag, arrow keys |
| `component.resize` | Sets location (`x`, `y`) and/or size (`width`, `height`) per `changes[]` entry; the form takes `ClientSize` (or `Size`). | grips, Alt+arrows |
| `component.reparent` | Moves a control into another container, not into itself or a descendant. | outline drag |
| `component.rename` | Renames a component in both files (semantically with `Renamer` set). | `(Name)` row |
| `property.set` | Sets `property` of `component` (or `components`) from its text as typed in the grid; a default value removes the assignment. | property grid |
| `property.reset` | Removes the assignment. | Reset |
| `extender.set` | Sets the extender `property` of `provider` on `component` (or `components`) from its grid text: `provider.SetProperty(control, value)` in the control's block; the provider's default removes the call. | `ToolTip on toolTip1` rows |
| `extender.reset` | Removes the extender property's calls. | Reset |
| `event.wire` | Wires `event` to `handler` (stub written when new), or unwires with an empty name. | events tab |
| `handler.create` | Returns the wired handler, or creates the default one (`button1_Click`). Result: `handler`, `created`. | double-click |
| `binding.add` | Binds `property` of `component` to `path` on the form's member `source` (`mode`, `sourceType`, `event`, `converter`, `convertBack`, `defaultValue`, `nullReplacement`). | automation |
| `binding.edit` | Changes the given arguments of a binding (`newProperty` binds another property); an empty string clears an optional one. | automation |
| `binding.remove` | Removes the binding of `property` of `component`. | automation |
| `breakpoint.add` | Adds a breakpoint `name` at `minWidth` (`minDpiScale`, `orientation`). | automation |
| `breakpoint.edit` | Changes a breakpoint (`newName`, `minWidth`, `minDpiScale`, `orientation`); a rename carries its overrides. | automation |
| `breakpoint.remove` | Removes a breakpoint and its overrides. | automation |
| `breakpoint.activate` | Chooses the breakpoint being designed (empty: the base values); changes no file. | automation |
| `code.relocate` | Moves what is not UI initialization into the code-behind. Result: `moved`, `summary`. | Save, Save As |
| `history.undo`, `history.redo` | One step back or forward, in both files; the preview shows the diff. | Home tab, Quick Access Toolbar, Ctrl+Z / Ctrl+Y |
| `form.render` | Renders the form's client area with its controls to a PNG, at `scale` 0.25 to 4, into `file` or as base64 `png`; `vision` (`deuteranopia`, `lowAcuity`, …) and `severity` show it as seen with a colour-vision deficiency or low vision. Changes nothing. | automation |

`form.render` draws the scene onto an off-screen bitmap. Each owner-drawn control paints itself
through `OwnerDrawnControl.DrawTo`, offset and zoomed to its place, and is clipped to its container.
When a backend runs, the bitmap is the platform's `CreateBitmapSurface`, with real text. In a headless
host the managed `SoftwareBitmapSurface` is used: shapes are exact, but text is drawn as greeked bars,
because there is no font engine. `DesignerCommands.BitmapFactory` picks another surface. The picture
is the same whichever document tab is active. Collapsed panels and inactive pages within the
form stay hidden.

`DesignSession` is the windowless host: history, surface, inspector, outline and command layer, wired
as the designer app wires them. Tool servers, scripts and tests drive it.

## The rule engine

Checks over the design document are `DesignRule`s, and a `DesignRuleEngine` runs them. A rule has:

- an id (`NFD2001`), a title, a category and a default severity;
- `Check(component, context)`, which returns findings. A finding names the component and the
  property, has a message, and may offer fixes. A fix is a designer command with its arguments.

The context gives the rule the document, the catalog and the live scene (controls with their bounds),
so a rule reads typed properties without reflection.

```csharp
var session = DesignSession.Open(designerText, code);
session.Rules.Settings = DesignRuleSettings.Load("Forms/MainForm.Designer.cs"); // the .editorconfig severities
foreach (var finding in session.Rules.Findings)
  Console.WriteLine(finding);              // button1: warning NFD2001: button1 (...) reaches outside the form ...
session.Rules.ApplyFix(session.Rules.Findings[0].Fixes[0]);   // one undo step; the finding goes away
```

The engine follows the document's history, so it sees commands, undo, redo and reloads alike. After
each change it compares every component with its state before the change. It re-checks a component
with a rule only when the component is new, changed its type or parent, or changed one of the
properties in the rule's `Properties` set. A rule that `WatchesRelatives` also re-checks the parent and
children of a changed component: a clipping check re-runs for the children when their container is
resized. `CheckCount` counts the single checks.

A rule turned off in `.editorconfig` (`none`) does not run. In the designer app, findings show as a
badge on the component's top-right corner, coloured by severity, as rows in the Errors pane and as a
count in the status bar. The hamburger menu's **Rules** menu lists them, with *Select* and each fix as
sub-items. The rules, their ids and the
`.editorconfig` keys are listed in [designer-rules.md](designer-rules.md).

## Data bindings

The code model reads and writes data bindings (#220). Following the owner's decision on #177, a binding
is one `Bind` statement in `InitializeComponent`, after the components are set up, against a member
of the designed type that the code-behind declares; the designer never creates the view model, so
injected view models and ones without a parameterless constructor work alike:

```csharp
this.nameLabel.Bind(this.ViewModel, nameof(PersonViewModel.Name), m => m.Name, (c, v) => c.Text = v);
this.nameTextBox.Bind(this.ViewModel, nameof(PersonViewModel.Name), m => m.Name, (c, v) => c.Text = v,
    (m, v) => m.Name = v, c => c.Text, (c, h) => c.TextChanged += h, (c, h) => c.TextChanged -= h, BindingMode.TwoWay);
```

(one line each in the file). These are the toolkit's own lambda overloads (`BindingExtensions`), so a
binding is compiled code: no reflection, AOT-safe. `DesignBinding` models one statement: target component
and property, source member and property path, mode, the view model's type for `nameof` (a string literal
without it), the change event for the modes that write back (default `<Property>Changed`), converter and
convert-back methods of the form (`m => this.Shout(m.Name)`, `(m, v) => m.Name = this.Parse(v)`), and the
`defaultValue:` and `nullReplacement:` arguments as code.

`DesignDocument.Bindings` (and `DesignComponent.Bindings`) list them; `AddBinding`, `SetBinding` and
`RemoveBinding` edit them, and the commands `binding.add`, `binding.edit` and `binding.remove` do the same
as one undo step each. A new binding goes after the last one, before `OnComponentsInitialized()`, and the
file gets `using Hawkynt.NativeForms.ComponentModel;` when it lacks it; an edit rewrites only that
statement and a removal deletes only its lines. Hand-written bindings in the same shape are read whatever
their lambda parameter names; any other `Bind` call is kept verbatim, listed in `UnmodeledBindings` and
shown read-only. Removing a component removes its bindings.

`DesignBindingSources.Find(compilation, "Sample.PersonForm")` lists the members of the designed type, in
any part of it, whose type notifies changes (`INotifyPropertyChanged`, which `ObservableObject`
implements), with their public properties, read from the workspace's semantic model: the choices for a
binding's source and path.

## Responsive breakpoints

A form's breakpoints (#264) and their property overrides are part of the code model. In
`InitializeComponent` a breakpoint is one `this.Breakpoints.Add(new Breakpoint("Narrow", 0));`
statement, with `{ MinDpiScale = 1.5, Orientation = BreakpointOrientation.Landscape }` when it needs
them. An override is one
`this.AddBreakpointOverride("Narrow", this.sidePanel, "Visible", static c => c.Visible, static (c, v) => c.Visible = v, false);`:
the table the form applies when the breakpoint becomes active, read and written through the lambdas
with no reflection. The base value stays in the component's ordinary assignment.

`DesignDocument.Breakpoints` and `BreakpointOverrides` (and `DesignComponent.BreakpointOverrides`)
list them. `AddBreakpoint`, `SetBreakpoint` (a rename carries the overrides) and `RemoveBreakpoint`
(its overrides go too) edit the breakpoints. `SetBreakpointOverride` and `RemoveBreakpointOverride`
edit the overrides; a changed value replaces only the value's text. Removing a component removes its
overrides. A statement in another shape, such as a getter that reads a different property, is kept
verbatim and read-only. An unedited file writes back byte-identical.

`breakpoint.activate` chooses the breakpoint being designed (`DesignerCommands.ActiveBreakpoint`).
While one is active, `property.set` writes an override for it and leaves the base value alone, and
`property.reset` removes the override. An empty name designs the base values again. All breakpoint
commands are undo steps.

## Resource files

`.resx` files are in scope for the designer (epic #179). `ResxDocument` reads and writes them without
losing anything: an unedited file writes back byte for byte, and an edit rewrites only the row it
touches, so the file's order, whitespace, line endings and byte-order mark stay as they were.

```csharp
var strings = ResxDocument.Load("Strings.de.resx");
strings.SetValue("Greeting", "Hallo");          // a missing key becomes a new string row
strings.SetComment("Greeting", "Start page");
strings.Rename("Save", "SaveCommand");           // refused when the new key exists
strings.Remove("Obsolete");                      // the row and its line
strings.Save("Strings.de.resx");
```

Each row is a `ResxEntry`: name, value text, comment, `type`, `mimetype` and `xml:space`, and whether it
is a `<data>` or a `<metadata>` row. The model reads values as text and never loads a type, so
`Kind` tells what a value is from its attributes alone:

| Kind | Rows | Editable |
| --- | --- | --- |
| `String` | no `type`, no `mimetype` | yes |
| `Primitive` | `System.Int32`, `System.Boolean`, … as invariant text | yes |
| `Typed` | another type's converter text (`System.Drawing.Size` as `75, 23`, an enum member) | yes, as text |
| `ByteArray` | `bytearray.base64`: images, icons, files (`GetBytes()`) | yes |
| `FileReference` | `System.Resources.ResXFileRef`: `path;type[;encoding]` (`FileReference`) | yes |
| `Serialized` | `binary.base64` or `soap.base64` | no: kept verbatim, never deserialized |

Assembly aliases (`<assembly alias="System.Drawing" …/>`) resolve with `ResolveTypeName`; headers are in
`Headers`; a key that occurs twice is listed in `DuplicateKeys`, and only its first row is edited. New
rows follow the file's indentation and line ending, laid out as `ResXResourceWriter` does (base64 wrapped
at 80 characters). `ResxDocument.CreateEmpty()` starts a new file from the Visual Studio template.

Culture files are grouped by base name with `ResxCultureSet`: `Strings.resx` (neutral), `Strings.de.resx`
and `Strings.fr-CA.resx` form one set. The culture is the last dotted part of the file name when it is a
culture name, as MSBuild's `AssignCulture` reads it, so `Main.Designer.resx` has none. Nothing has to be
configured for the build: `.resx` files are `EmbeddedResource` items, and the SDK compiles
`Strings.de.resx` into `de/<App>.resources.dll`.

The format follows dotnet/winforms' `ResXResourceReader` and `ResXResourceWriter` (MIT) without their
`BinaryFormatter` and `TypeConverter` paths; the empty template is theirs
(`NativeForms.Design/Resources/THIRD-PARTY-NOTICE.dotnet-winforms.txt`). The round-trip tests run over 22
real-world files from that repository.

### Typed resource accessors

An application reads its resources through accessors the toolkit's source generator writes, with no
reflection, no `ResourceManager` and no satellite-assembly lookup at run time. Give the `.resx` files
to the compiler as `AdditionalFiles`, the culture files included:

```xml
<ItemGroup>
  <AdditionalFiles Include="Resources\Strings*.resx" />
  <!-- Optional: the accessors carry the values, so nothing needs the embedded copies. -->
  <EmbeddedResource Remove="Resources\Strings*.resx" />
</ItemGroup>
```

`Resources/Strings.resx` with `Strings.de.resx` and `Strings.de-CH.resx` becomes
`internal static partial class Strings` in the namespace of the folder (`<RootNamespace>.Resources`):

```csharp
label.Text = Strings.Greeting;                 // one property per string row
var key = Strings.Keys.Greeting;               // the keys as constants
var text = Strings.GetString("Greeting");      // by key, null when there is none
ReadOnlySpan<byte> png = Strings.Logo;         // byte arrays, from static data
DecodedImage logo = Strings.Images.Logo;       // images, decoded by ImageDecoder (PNG, ICO, BMP, JPEG, GIF)
ResourceManager rm = Strings.ResourceManager;  // the same tables behind System.Resources.ResourceManager
```

`Strings.ResourceManager` is for code written against `ResourceManager`: `GetString(key)` and
`GetObject(key)` (a string, or a `byte[]` for a byte resource) read the generated tables, the current
`Application.UICulture` without a culture argument, else that culture's name and its parents. It only
overrides those lookups, so it needs no embedded `.resources`, no satellite assembly and no reflection.

The values of every culture are compiled into the assembly, and each read picks them by
`Application.UICulture`: assigning `Application.UICulture = "de"` switches every accessor at once, and
`UICultureChanged` tells the UI to re-read. The lookup runs from the most specific culture to the
neutral file (`de-CH`, then `de`, then neutral; `Application.UICultureFallbacks`), per key, so a key
missing in `de` shows the neutral text. `UICulture` is a culture name rather than a `CultureInfo`, so
this works under `InvariantGlobalization`, which the toolkit's projects set; where the runtime can
create the culture, `CultureInfo.CurrentUICulture` follows it.

A renamed key renames its property, so every stale use is a compile error. A key that is not an
identifier is made one (`button1.Text` → `button1_Text`, a clash gets `_2`; info NFG022). Rows without
an accessor kind are reported as NFG021 and skipped: serialized objects, file links (embed the file
instead) and typed values such as `System.Drawing.Size`. A file that does not parse is warning NFG020.
The demo takes its window title from such an accessor (`--culture de` shows it in German), so the
NativeAOT publish in CI covers the generated code. A form's own `.resx` (one with a `$this.` row) gets no
accessor class, since that class would clash with the form; see the next section.

### Localizable forms

Choose **View → Culture** or use the language menu beside the zoom control. A yellow banner
identifies the language being edited. The list comes from the resource files beside the form.
For example, opening `MainForm.de-CH.resx` through the form's language menu shows Swiss German
overrides, then any German translations, then the defaults. Editing the caption or size of a
button changes only the Swiss German file. Use **Default** for code, wiring and structural changes.

Undo and redo apply to the current editing session for that language. Switching languages keeps
unsaved translations. Each new visit starts a fresh translation undo history. Opening code returns
to the default form. **Save As** copies translations with the form. If a translation you edited
has also changed on disk, save a copy or reload before continuing.

For right-to-left languages such as Arabic the preview mirrors the scene while keeping the
coordinates stored in the form. The **Errors** pane and surface show warning `NFD2320` for text
that may be clipped in a button, check box, radio button or fixed-size label. The check estimates
the space available for a caption. Review multiline labels and platform font differences visually.
The editable surface uses the toolkit's themed controls for those four types to support mouse
press and drag. This has no effect on the generated application's widget preferences.

A form can show different property values per language: text, sizes and positions, fonts, reading
order (#231). Set **Localizable** on the form (Design category in the inspector). The neutral values
stay what they are, literals in `InitializeComponent`, so the code reads as before. Each language
keeps only what it changes, in `MainForm.<culture>.resx`, under the names WinForms uses:

```xml
<!-- MainForm.de.resx -->
<data name="saveButton.Text" xml:space="preserve"><value>Speichern</value></data>
<data name="saveButton.Size" type="System.Drawing.Size, System.Drawing"><value>96, 23</value></data>
<data name="$this.Text" xml:space="preserve"><value>Einstellungen</value></data>
```

`MainForm.resx` holds the `$this.Localizable` metadata row, as Visual Studio writes it, and
`InitializeComponent` ends with `this.ApplyCultureResources();` before its closing layout call. The
toolkit's source generator writes that method from the `.resx` files. It contains one method per
culture with typed assignments (`this.saveButton.Size = new global::System.Drawing.Size(96, 23);`).
There is no `ComponentResourceManager.ApplyResources`, no `ResourceManager` and no reflection, so it
trims and publishes with NativeAOT. Give the files to the compiler as for accessors, and keep them out
of the embedded resources. The typed rows would otherwise need `System.Resources.Extensions`, and
nothing reads them at run time:

```xml
<ItemGroup>
  <AdditionalFiles Include="MainForm*.resx" />
  <EmbeddedResource Remove="MainForm*.resx" />
</ItemGroup>
```

At run time the form follows `Application.UICulture`. The first call records the neutral value of
every property a language changes. Each later call restores those values, then applies the language
from the least specific culture to the most specific one (`de`, then `de-CH`). Assigning
`Application.UICulture` re-applies the values to every open localizable form, and switching back to
the neutral culture shows the literals again. A form unsubscribes when it closes, and the subscription
holds the form only weakly.

The generator checks every row against the form's members and the property's type. It reads the text
WinForms' type converters write: `75, 23`, `Top, Left`, `Segoe UI, 9pt, style=Bold`, `Red` or
`255, 128, 0`, numbers and Booleans in invariant form, and enum members by name. Supported types are
strings, numbers, Booleans, characters, enums, `Point`, `Size`, `Rectangle` (and their `F` forms),
`Padding`, `Font` and `Color`. A row for a member the form lacks, a value that does not parse, or
another type (images, for now) is warning NFG024, and the row is skipped. A `.resx` marked localizable
without a partial class of that name in the same folder is warning NFG023.

The code model is `DesignLocalization` (`NativeForms.Design`):

- **`SetLocalizable(on)`** sets the metadata row and the call. Neutral values found in `MainForm.resx`,
  where WinForms keeps them, move into the code as literals.
- **Turning it off** keeps the culture files: the row says `False` and the generator ignores them until
  the form is localizable again.
- **Reading and writing values:** `GetValue` and `SetValue(component, property, culture, value)` read
  and write either side (empty culture: the code). `GetEffectiveValue` falls back from `de-CH` to `de`
  to neutral. `Overrides(culture)` lists a language's values.
- **Renames and deletes:** `RenameComponent` and `Prune` keep the rows in step with the components.
  The designer's save calls `Synchronize`, so undo and redo of Localizable, and deleted components,
  reach the `.resx` files.

`DesignResourceValue` converts between a `DesignValue` and its `.resx` row. The demo's Help > About is
a localizable form (`--culture de` shows it in German).

### The resource editor

`nativeforms-designer resx Strings.resx` (or any `.resx` file given to the designer or opened with File >
Open) shows the file and all its languages as one table, built from the toolkit's own controls. The
columns are Key (frozen on the left), Type, Comment, Neutral and one column per language. Each language
header shows the culture code and, when the runtime has culture data, the language's native name.

- **Severity.** A key a language lacks is *missing*: its cell is red with an error icon and shows,
  greyed, the neutral value the user sees at run time. A value equal to the neutral one is
  *untranslated*: amber with a warning icon. A cell changed since the last save is blue. The tooltip
  says which.
- **Editing.** Type in a cell or press F2. A value with line breaks opens the edit window, as does
  Edit > Edit value in a window (Ctrl+Enter). That window shows the neutral value above the
  translation. Emptying a missing cell leaves it missing. Images, icons and other files are replaced
  from a file rather than typed (see Typed resources below).
- **Keys.** Add (Ctrl+N), Duplicate (Ctrl+D) with all translations, Rename and Remove act on every
  language at once. Sort by any column header, or View > Group by prefix: `Menu.File.Open` sits under
  a `Menu.File` header.
- **Languages.** The language picker in the toolbar adds a column; it searches by English name, native
  name and code and shows flags. Language > Remove current language drops the current column, and the
  save deletes its file.
- **Finding things.** The toolbar filters to all keys, missing in any language, missing in one
  language, or changed since save, and by value type. The search box matches keys, comments and the
  values of every language, optionally as a regular expression (`.*`). It selects the first match's
  row and makes the matching language's cell current.
- **View > Wrap long values.** Values break over several lines in taller rows; this uses the grid's
  `DataGridViewColumn.WrapText`.
- **Statistics.** The status bar shows the share of neutral strings each language translates, as a
  percentage and a bar.
- **Undo and save.** Every edit is one undo step (Ctrl+Z, Ctrl+Y), and a batch such as an import is one
  step too. The steps are byte snapshots of the files, so an edit that is undone saves back
  byte-identical. Save (Ctrl+S) writes only the files that differ from disk. A new language's file is
  created on the first save after it gets a value, and holds only the entries edited. Closing with
  unsaved changes asks first.

- **Translators.** File > Export translations writes CSV with every language, or XLIFF 1.2 or 2.0 for
  the current column's language. File > Import translations reads them back. The diff preview lists
  every added and changed value and every unknown key. Unknown keys are added only when the user
  ticks the option. The whole import is one undo step.

- **Suggestions.** With a provider named in the settings (`"translationProvider": "pseudo"`),
  Edit > Suggest translations (Ctrl+T) fills the selected rows, or every missing and untranslated cell
  of the current language, as one undo step. Each suggestion is marked *needs review* (purple). Edit >
  Accept suggestion clears the mark. Without a provider the commands are not shown and nothing is
  called.

The model is `ResourceTable` in `NativeForms.Design`, for hosts without a window:
`Load(path)`, `Keys`, `Cultures`, `GetState(key, culture)`, `Filter(ResourceFilter)`,
`Search(text, regex)`, `TranslatedRatio(culture)`, the edits (`SetValue`, `SetEntry`, `SetComment`,
`AddKey`, `RemoveKey`, `DuplicateKey`, `RenameKey`, `AddCulture`, `RemoveCulture`, `Batch`), `Undo`,
`Redo`, `IsDirty` and `Save`.
### Exchanging translations

`ResourceExchange` (`NativeForms.Design`) carries the text rows of a `ResourceTable` (strings and
primitives) to translators and back. Images and other kinds stay in the files.

| Format | Export | Import |
| --- | --- | --- |
| CSV (RFC 4180) | UTF-8 with BOM; `Key`, `Comment`, `Neutral`, one column per culture; fields with commas, quotes or line breaks quoted | columns found by header; a column that is not a culture is skipped with a warning |
| XLIFF 1.2 | a `trans-unit` per key (`resname`), the neutral value as `source`, `target` with `state` `translated` or `needs-translation`, the comment as `note` | `target` of every unit, under `target-language` |
| XLIFF 2.0 | a `unit` per key (`name`), one `segment` with `state` `translated` or `initial`, a `target` only where the language has a value, the comment in `notes` | `target` of every segment, under `trgLang` |

`ResourceExchange.Plan(table, import)` is the diff preview: `Added` (the language had no value),
`Changed` and `UnknownKey` changes, new languages and the reader's warnings. `Apply(table, plan,
addUnknownKeys)` applies it as one `Batch`. An empty cell or target means "not translated" and never
clears a value. Inline XLIFF markup contributes its text. Comments are exported but not imported, so a
translator's notes do not overwrite the developer's. Exporting and importing again without changes
changes nothing. The formats are implemented from the OASIS XLIFF 1.2 and 2.0 specifications and RFC
4180.

### Translation suggestions

`ITranslationSuggestionProvider.SuggestAsync(items, sourceCulture, targetCulture, glossary)` suggests a
batch of translations. A provider is never wired in by the toolkit. A host registers factories in a
`TranslationSuggestionProviders` list, and the designer settings select one by name. Nothing is loaded
from an assembly path: that would need reflection, which the designer app does not use. The factory
runs only when its provider is selected, and the provider is called only when the user asks.
`TranslationSuggestions.SuggestAsync(table, provider, culture, keys)` sends the neutral text and
comment of the text keys. It writes the answers as one `Batch` and marks each with the culture row's
comment `needs review`. XLIFF 1.2 exports carry `state="needs-review-translation"`. `Accept` removes the
mark.

The designer registers one provider, `pseudo` (`PseudoLocalizationProvider`). It accents every letter,
pads the text with `!` by the growth a translation typically brings, and brackets it: `Save` becomes
`[Šåvé !!!]`. Format items such as `{0}` are kept. The result shows clipped text and strings that were
never localized.

### Typed resources

The editor shows what a value is, not only its text (#229). The Type column summarises it
(`Image, 48 × 48 PNG, linked`), and image and icon cells carry a thumbnail. View > Gallery (Ctrl+G)
replaces the table with a grid of the images and icons.

- **Details.** The pane on the right lists the selected resource: its .NET type, a value row per
  language, and for files the path, the size, the image format and size, and every size an icon
  holds. A larger preview sits below it.
- **Typed values.** Numbers (`System.Int32`, `System.Double` and the other primitives), Booleans and
  colours get a matching editor. A value the resource reader could not read back is refused with the
  reason, and colours are stored the way WinForms writes them (`Red`, `255, 128, 0`).
- **Adding files.** Drop files onto the table or use Edit > Add files. Each becomes a key named after
  the file. Images are read as `Bitmap`, `.ico` as `Icon`, `.txt` and similar as text, anything else as
  a byte array. By default a file is linked (a `ResXFileRef` relative to the `.resx`, as Visual Studio
  does); View > Embed added files stores the bytes in the `.resx` instead. Adding several files is one
  undo step.
- **Per language.** Edit > Replace from file sets the current cell's language to another file, so a
  German screenshot is a translation like any string. Edit > Export to file saves the value.
- **Missing files.** A linked file that is not there is red, with the path in the tooltip. Edit >
  Relink file points the resource at the file's new place, keeping its type. Edit > Open containing
  folder opens the file's folder.

`ResourceValues` (`NativeForms.Design`) is the model: `Describe(entry, directory)` reads the type,
the file facts and the image header (PNG, GIF, BMP, JPEG, ICO) without decoding the image,
`FromFile` builds a linked or embedded entry, `Normalize` checks typed text, and `Relink` moves a
link. `ResourceTable` adds `Describe`, `AddFiles`, `ReplaceFromFile`, `Relink` and `ExportValue`.

### Renaming keys and finding uses

When the `.resx` file belongs to a project (a `.csproj` in its folder or above), the editor loads that
project's code and renaming a key becomes a refactoring (#230):

- **Rename.** Edit > Rename resource, or typing over a key in the grid, renames the key in every
  culture file. It also updates every use of the generated accessor (`Strings.Greeting`,
  `Strings.Keys.Greeting`, `Strings.Images.Logo`) and every lookup by name (`Strings.GetString("Greeting")`,
  `GetString`, `GetObject` and `GetStream` on a `ResourceManager`). One Undo takes back the key and the
  code together, and Redo puts both back.
- **Refused renames.** A rename is refused with the reason when the new key exists, when its accessor
  would clash with a member of the accessor class (`GetString`), or when the changed code would no
  longer compile.
- **Files edited elsewhere.** Undo and Redo write a code file only while it still has the text the
  rename left. A file changed in another editor in the meantime is left alone and named.
- **Uses.** A Uses column counts each key's uses, with `unused` in grey and the first uses in the
  tooltip. Edit > Find usages (Shift+F12) lists every use with file, line and code; Open opens the
  file.
- **From code.** A rename started on an accessor member in the code view (F2 on `Strings.Greeting`)
  renames the key the same way. The result includes the `.resx` files, and the new key is the
  identifier typed.

Without a project the editor works as before: renames stay in the `.resx` files and the Uses column is
not shown. The project is loaded the way the code view loads it, with MSBuild when an SDK is found.
Otherwise it is loaded ad hoc, and then the project's `AdditionalFiles` items (plain paths, `*` in the
file name, `**` folders) give the generator its `.resx` files.

`ResourceKeyRefactoring` (`NativeForms.Design`) is the model. `FindUsagesAsync` and
`FindAllUsagesAsync` find uses with Roslyn's `SymbolFinder` and the lookups' semantic model, generated
code excluded. `PlanRenameAsync` computes the new text of every code file without writing anything,
and `AccessorName` names a key's member the way the generator does. The keys of a localizable form's
`.resx` (`button1.Text`) follow a component rename instead (#231).

## The assistant: providers and the tool loop

The assistant talks to a hosted language model through `IChatProvider`, a vendor-neutral interface
(#244). A provider lists its models and streams one reply to a conversation. The Anthropic and
OpenAI-compatible providers wrap their vendors' SDKs. The pane, the tool loop and the tests only see the
interface.

```csharp
var loop = new AssistantToolLoop(provider, new DesignerCommandTools(session.Commands)) {
  Model = "claude-opus-5-5",
  System = "You help design NativeForms forms.",
  Approval = gate,                              // IAssistantApproval; default: run every call
};
await foreach (var e in loop.RunAsync(ChatMessage.User("Make OK the default button."), [selection, screenshot]))
  switch (e) {
    case AssistantStreamed { Event: ChatTextDelta d }: pane.Append(d.Text); break;
    case AssistantToolExecuted x: pane.ShowCard(x.Call, x.Result); break;
    case AssistantTurnStopped s: pane.ShowNotice(s.Explanation); break;
  }
```

- **A request** has the model, the system prompt, stable context (the designer's schema, the project), the
  conversation, the tools and volatile context. A message is a list of parts: text, images, tool calls,
  tool results and reasoning. Reasoning keeps the provider's own data, such as a thinking signature, so
  it goes back unchanged. Volatile context (the selection, a screenshot, the latest diff) goes after
  everything a provider caches and is not kept in the conversation.
- **A reply** streams as `ChatTextDelta`, `ChatReasoningDelta`, `ChatToolCallStarted` and
  `ChatToolInputDelta`. It ends with one `ChatCompleted`, which carries the whole message, the stop
  reason (`EndTurn`, `ToolUse`, `MaxTokens`, `Refusal`, `Error`) and the token usage.
- **Tools are the designer commands.** `DesignerCommandTools` offers one tool per command (`property.set`
  becomes `property_set`, as providers allow no dots), with the command's argument schema. `Filter`
  narrows the list.
- **The tool loop** runs a turn round by round. Each tool call's input is parsed as JSON (never by string
  matching) and validated against the command's schema. On a failure, an unknown tool, or a command
  that refuses its arguments, the call does not run, and the reason goes back to the model as an error
  result. A valid call then goes to the approval gate, `IAssistantApproval`, which can decline it. An
  approved call runs through `DesignerCommands.Execute`. All steps of one turn share a merge key, so one
  undo reverts the turn.
- **Stops.** A reply that ends with `max_tokens`, a refusal or an error runs none of its tool calls.
  `AssistantTurnStopped` says why, and the conversation keeps no call without a result. A turn still
  calling tools after `MaxRounds` model calls stops too.
- **Providers are plugins.** An `IChatProviderFactory` per kind (`anthropic`, `openai`) creates providers
  from a `ChatProviderSettings` entry: name, base URL, the API key's id in the OS secret store,
  organization, extra headers, default model and options. The host registers factories in a
  `ChatProviderCatalog`, an explicit list. There is no assembly scanning and no reflection.
- **Nothing is sent** until the user has configured a provider and starts a request. Creating providers
  and loops makes no call.
- **Tests without network.** `FakeChatProvider` plays scripted replies. `RecordedChatProvider` replays a
  JSON transcript: replies of `text`, `reasoning`, `tool_call`, `tool_input` and `stop` events. A reply
  can state what its request must contain, such as the last user text or the number of tool results and
  errors. The assistant tests run under `NetworkGuard`, an `EventListener` on the runtime's DNS and socket
  telemetry. It fails the test during which a host was looked up or a connection left the machine.
  Requests answered by a replay handler resolve and connect nothing, so they pass.

### The Anthropic provider

`AnthropicChatProvider` (kind `anthropic`, #247) talks to the Messages API through the official Anthropic
C# SDK (NuGet `Anthropic`, Apache-2.0). Its default model is `claude-opus-5-5`.

```csharp
var catalog = new ChatProviderCatalog().Add(new AnthropicChatProviderFactory());
var settings = new ChatProviderSettings {
  Kind = "anthropic", Name = "Anthropic",
  BaseUrl = "https://gateway.example.com",         // optional; default https://api.anthropic.com
  ApiKeyId = id,                                    // the key's id in the OS secret store
  Headers = new Dictionary<string, string> { ["X-Team"] = "forms" },    // optional extra headers
  Options = new Dictionary<string, string> { ["effort"] = "high" },     // low, medium, high, xhigh, max
};
var provider = catalog.Create(settings, keys.Read);
```

- **Streaming.** Every request streams. Text, thinking and tool-input deltas map to the chat events as they arrive.
- **Adaptive thinking**, with summarized thinking text. `Options["thinking"] = "omit"` leaves it out for
  endpoints that reject it. Thinking blocks keep their signature (and redacted blocks their data) in
  `ChatReasoning.ProviderData`, so they go back unchanged with the next request of the turn.
- **Tools** are sent with eager input streaming. The tool loop then validates each input against the
  command's schema before it runs. A reply that stops at `max_tokens` or with a refusal runs no tool.
- **Prompt caching.** The system prompt and the stable context are system blocks; the last one carries
  the cache breakpoint. Volatile context goes into the last user message, after the cached prefix.
- **Custom endpoints.** The base URL, extra headers and the model list (`ListModelsAsync`, paged) come
  from the settings. The key is sent as `Authorization: Bearer`, as the SDK does. The provider never
  reads `ANTHROPIC_API_KEY` or other ambient credentials: no key in the settings means no key.
- **Errors** come back in plain words with the status code (401: "The API key was rejected (401): check
  the key in the provider settings"). The SDK retries transient failures twice.
- **Tests** replay hand-written SSE fixtures (`Assist/Fixtures/anthropic-*.sse`) through
  `ReplayHttpHandler`, an `HttpMessageHandler` that also records each request, so the request body,
  headers and URL are asserted without a network.

### The OpenAI-compatible provider

`OpenAIChatProvider` (kind `openai`, #248) talks to OpenAI and to OpenAI-compatible endpoints such as local
servers and gateways. It uses the official OpenAI .NET SDK (NuGet `OpenAI`, MIT).

```csharp
var settings = new ChatProviderSettings {
  Kind = "openai", Name = "Local",
  BaseUrl = "http://localhost:11434/v1",            // default https://api.openai.com/v1
  DefaultModel = "qwen3-coder",
  Options = new Dictionary<string, string> { ["api"] = "chat" },   // chat or responses
};
```

- **Two APIs.** `api` = `chat` uses Chat Completions, which compatible servers implement. `responses` uses
  the Responses API. Without the option, OpenAI itself (no base URL) gets the Responses API and any other
  endpoint gets Chat Completions.
- **Streaming** in both. Text, tool-call arguments and, with the Responses API, reasoning summaries map to
  the chat events as they arrive. Tools are function tools with the commands' JSON schemas. Images go as
  base64 data URLs.
- **Stops.** `length` and `max_output_tokens` become `MaxTokens`, a refusal or the content filter becomes
  `Refusal`. The tool loop runs no tool call from such a reply.
- **Stateless Responses.** `store` is off, so the whole conversation is sent each time. Reasoning comes
  back with its encrypted content and goes back unchanged in the next request.
- **Custom endpoints.** The base URL, organization, extra headers and the model list (`GET /models`) come
  from the settings. The key is sent as `Authorization: Bearer`. Without a key there is no
  `Authorization` header, and `OPENAI_API_KEY` is never read.
- **Effort.** `Options["effort"]` (`minimal` … `max`) sets the reasoning effort. With the Responses API it
  also asks for reasoning summaries.
- **Tests** replay hand-written SSE fixtures for both APIs (`Assist/Fixtures/openai-*.sse`) through
  `ReplayHttpHandler`.

The SDK marks its Responses API types as evaluation-only (`OPENAI001`). The provider suppresses that
diagnostic, and the request-shape tests catch a change in a future SDK version.

## API keys and the OS secret store

The assistant's provider keys live only in the operating system's secret store, never in the settings
file, a project file or a log (#245). Settings keep an opaque id (`nf-key-` and 32 hex digits) in the
key's place.

| OS | Store | Entry |
|---|---|---|
| Windows | Credential Manager, encrypted by DPAPI (`CredWriteW`, `CredReadW`, `CredDeleteW`) | generic credential `NativeForms Designer/<id>` |
| macOS | Keychain (`SecItemAdd`, `SecItemUpdate`, `SecItemCopyMatching`, `SecItemDelete`) | generic password, service `NativeForms Designer`, account `<id>` |
| Linux | Secret Service through libsecret: GNOME Keyring, KeePassXC, KWallet | schema `org.hawkynt.NativeForms.Designer`, attribute `id`, default collection |

```csharp
var keys = new ApiKeyVault(SecretStores.ForCurrentPlatform(), SecretRedactor.Shared);
var id = keys.Save(typedKey);          // the id goes into the settings, the key into the OS store
var key = keys.Read(id);               // after a restart; null when the entry is gone
```

- **No fallback.** On Linux without a running Secret Service, saving throws `SecretStoreException`
  with a message naming what to start (`gnome-keyring-daemon`, KeePassXC's Secret Service integration,
  KWallet). Nothing is written to disk instead.
- **Redaction.** `ApiKeyVault` registers every key it saves or reads with `SecretRedactor`. The
  redactor masks those, and anything shaped like a key, as `[redacted]`: `sk-…` and `sk-ant-…`
  tokens, `Authorization: Bearer …`, `x-api-key: …`, `api_key=…`. The designer's console output and
  error output go through a `RedactingTextWriter`. It redacts per line, so a key written in pieces is
  still masked.
- **Tests.** Credential Manager and the Keychain are tested on their CI legs (`OsSecretStoreTests`).
  `LibSecretStoreTests` starts a private D-Bus session bus with nothing on it and checks its GUID first,
  so the desktop's own keyring is never touched. It tests the "no Secret Service" failure, then starts
  `gnome-keyring-daemon` on that bus for the round trip. Set `NATIVEFORMS_TEST_KEYRING_DAEMON` to a
  daemon that is not on `PATH`. The Linux CI leg installs GNOME Keyring, so both tests run there.

## The approval gate

Nothing an automated caller does changes the design without the user seeing it first (#249).
`AssistantApprovalGate` sits between the assistant (and later MCP clients) and the command layer. It
previews each change with `DesignerCommands.Preview` and, depending on the mode, lets it through or asks.

```csharp
var gate = new AssistantApprovalGate(session.Commands);
var view = new AssistantApprovalView(gate) { Dock = DockStyle.Fill };
gate.Ask = view.AskAsync;                     // each change waits in the view until the user answers
var loop = new AssistantToolLoop(provider, tools) { Approval = gate };
```

- **The view** shows who asks and what (`Assistant wants to: Set property (property.set) — Set Text`),
  one tab per file with the change as a unified diff, added lines on green and removed lines on red,
  and **Apply**, **Skip** and **Apply all**. It is read-only. A change that arrives while another
  waits is queued behind it. Cancelling the turn skips what is still waiting.
- **Modes.** *Ask for every change* (the default), *Ask for code changes only* (changes to the
  code-behind file wait, design changes apply at once) and *Apply automatically*. The mode picker in the
  view sets `gate.Mode`.
- **Skip** declines the change: the command does not run, and the model gets the tool result "The user
  declined this change." **Apply all** applies the rest of the same turn without asking.
- **Read-only commands never ask.** A command whose preview changes nothing (a query, a render) runs at
  once.
- **No asker, no change.** Without `Ask`, a change that needs asking is declined.
- **Undo.** Applied changes are normal undo steps. The tool loop groups a turn under one merge key, so
  one undo reverts the turn, whether its steps were approved one by one or applied automatically.
- **Activity log.** `gate.Activity` records every executed command with its origin, arguments and
  outcome (`applied`, `unchanged`, `failed: …`, `declined`). The origin comes from
  `DesignerCommandOrigin`: `User` for the designer's own UI, `Assistant` for the tool loop (its
  `Origin` property), `MCP: <client>` for MCP clients. It flows with async calls:
  `using (DesignerCommandOrigin.Use("MCP: vscode")) …`.

## The MCP server

External assistant tools drive the designer through the Model Context Protocol (#250). `DesignerMcpServer`
is built on the official MCP C# SDK (`ModelContextProtocol.Core`, Apache-2.0).

```bash
nativeforms-designer mcp MainForm.cs                    # stdio: the client starts the process
nativeforms-designer mcp --http 8765 MainForm.cs        # loopback HTTP; prints the endpoint and the token
```

- **Tools are the designer commands.** There is one tool per command of the command layer (`property.set`,
  `component.add`, `event.wire`, `form.render`, …), and the tool's input schema is the command's argument
  schema. Commands that land later show up as tools with no MCP code. Each call is parsed and validated
  against the schema first: invalid input returns a tool error naming the field, and nothing runs. A change
  is one undo step. `form.render` returns its picture as an image, headless too.
- **Resources.**

  | URI | Content |
  | --- | --- |
  | `nativeforms://project` | The project and the form's files |
  | `nativeforms://form/document` | The components with their types, parents, properties and events (JSON) |
  | `nativeforms://form/designer` | The `.Designer.cs` text |
  | `nativeforms://form/code` | The code-behind |
  | `nativeforms://form/diagnostics` | Problems in the designer file and the rule findings |
  | `nativeforms://commands` | The command descriptions |
  | `nativeforms://resources/<file>.resx` | The form's resource tables, one per culture |

- **Headless** (`mcp`). No window and no backend. Every change is saved at once, so the files on disk always
  show the last call. In stdio mode, standard output carries only the protocol, and messages go to standard
  error.
- **In the app.** *Serve over MCP* on the Tools tab serves the open form at `http://127.0.0.1:8765/mcp` and copies the
  token to the clipboard. Commands run on the UI thread, and every change goes through the approval gate:
  it waits in an approval window with its diff, and the activity log records `MCP: <client>` as its origin.
  These changes are not saved for you; they are undo steps like your own.
- **HTTP security.** The Streamable HTTP transport runs on `HttpListener` bound to `127.0.0.1`, so other
  hosts cannot connect. Each start creates a random token (32 bytes), which clients send as
  `Authorization: Bearer <token>`. Requests without it get 401. A request whose `Host` or `Origin` names
  another host is refused, which stops DNS rebinding from a web page. Each client has its own session
  (`Mcp-Session-Id`).
- **Tests.** Contract tests use the SDK's own client: over in-memory pipes for stdio, and over loopback
  HTTP with the token, without it and with a wrong one. A further test connects to the machine's other
  addresses and expects a refusal.

## Importing existing projects

Choose **File > Import project** or **Tools > Import project**. Pick a project or solution and
leave the destination blank for a separate copy. The wizard shows progress, opens the first
converted form and displays a report. Double-click an entry or press Enter to jump to the
corresponding code. Other files open in a read-only viewer.

The same conversion works from a terminal without a display.

```sh
nativeforms-designer import "My App.sln" --out "My App.NativeForms"
nativeforms-designer report "My App.NativeForms/migration.json"
nativeforms-designer import MyApp.csproj --no-build --report changes.md
nativeforms-designer import Legacy.csproj --code-page 1251
```

By default the importer runs `dotnet build` in Release mode on the result. **Build only projects
you trust.** Build steps can execute code. Turn off **Build after import** or supply `--no-build`
to inspect a conversion first. A failed build leaves the converted source and compiler locations
in the report for review. The command returns 0 for success, 1 for a conversion or build failure,
2 for invalid options and 130 for cancellation. Cancel or Ctrl+C stops the current operation.
Cancelling the build leaves the already converted files in place.

Use `--report` with a new filename to write JSON or with a `.md` extension for Markdown. An
existing `migration.json` in the input is preserved. The default report gets a distinct name in
that case. Use `--in-place` only if you intend to change the source tree. It creates a sibling
backup and cannot be combined with `--out`. Running the importer on the converted project again
skips the build and leaves the existing files, including the report, alone.

`ProjectImporter.ImportAsync` accepts a C# or Visual Basic project, a Visual Studio solution or an
XML solution. The importer follows project references and solution entries, also outside the selected
folder. It reports other project languages and skips links, build outputs, package caches and
version-control folders. It leaves the solution file intact, apart from renaming converted Visual Basic
projects. A project whose conversion stops
with an error is put back as it was and reported with the error and, where it points at one, the
file and line; the other projects still convert. When nothing converts (an F# project, say),
the copy and the report are still written, the build is skipped and the command returns 1.

A `.vbproj` is converted to a C# project before the WinForms import runs: the importer's own Visual Basic
lexer, parser and converter write the C#, `Handles` clauses become subscriptions, the application framework
becomes `Program.cs`, and `My.Settings`, `My.Resources` and `My.Forms` point at the imported settings,
resources and forms. [`visual-basic-import.md`](visual-basic-import.md) lists the supported subset and what
the report leaves for you, each entry with its Visual Basic file and line.

What lies outside the selected folder is pulled in, and the report lists each piece (#585):

- A referenced project that exists is copied with its folder and converted too, at the same place
  relative to the selected folder, so the references keep working. The copy is then rooted at the
  common folder of all of them; the entry point sits below it at its original relative path. Of that
  folder only the project's own files are copied: no folder of another project.
- A single file that a project includes or imports from outside (a linked source, a shared `.props`)
  is copied alone, at its relative place.
- A referenced project that does not exist, or an unconditional import of a missing file, is removed
  from the converted project, with its line, so the project still builds. A project of WinForms itself
  (`System.Windows.Forms.csproj` and its siblings in a dotnet/winforms checkout) is removed because
  NativeForms replaces it.
- An in-place import changes nothing outside the selected folder: a project there keeps pointing at
  the original, unconverted, and is reported.

Some solutions build the DataVisualization chart from source
([dotnet/winforms-datavisualization](https://github.com/dotnet/winforms-datavisualization), copied or forked). A
project, or a folder of one, that declares `System.Windows.Forms.DataVisualization.Charting.Chart` is such a copy (#1097).
The import leaves it out, with its project references, solution entry and item list entries, and the code that uses it
converts to `Hawkynt.NativeForms.Charting`. The report states that decision and lists the public members the copy
added to the original's API, because they are lost. The copy is converted like your own code instead when other code uses
a member or an overload the copy added, when one of its files also declares types of another namespace, or when it is the selected project
itself; the report gives the reason. `ProjectImportOptions.ChartSource` or `--chart-source package|convert` on the command
line overrides the default; `package` cannot leave out a copy in the last two cases. A type of another namespace that is only named `Chart` is not affected.

Only the files a project builds are converted, counted and checked (#666): its explicit item list or the SDK's
default patterns, then each `Include`, `Exclude` and `Remove` in order, `DefaultItemExcludes` and the items of
imported files included. So projects that share a folder (dockpanelsuite's themes) each convert and register their
own sources and `.resx` files, and a folder a project removes with `Compile Remove="Old\**"` stays as it was, with
the resources of its forms outside the build. The build itself does not run, so what only it can decide keeps a
file in: a conditional `Include` counts, a conditional `Remove` does not, and an `Include` through an unknown
property may name any file of the folder. A project without an SDK or an item list takes the whole folder.

The default destination is a sibling folder named `<project>.NativeForms`, next to the common
folder when the import pulls in projects from outside the selected one. You can supply an empty
folder with `ProjectImportOptions.OutputDirectory`. With `InPlace`, the importer takes a snapshot,
converts a copy, then leaves the snapshot in a sibling backup folder. It checks each original
against the snapshot before replacing it and rolls back replacements if the operation fails.
Importing the converted project again leaves the files untouched.

Sources from the .NET Framework era are often saved in the system's ANSI code page or as UTF-16.
The importer reads every C#, resource, project and settings file by its byte-order mark, then as
UTF-16 without one, the encoding an XML declaration names, or UTF-8, and otherwise in the project's
`CodePage` or `ProjectImportOptions.LegacyCodePage` (Windows-1252 by default; `--code-page 1253` or
`--code-page shift_jis` on the command line). It saves each such
file as UTF-8, with a byte-order mark when the original had one, and reports the encoding it read.
A file no encoding decodes is copied unchanged, left out of the conversion and reported. The
in-place backup keeps the original bytes.

Each converted project targets .NET 10. Legacy projects keep their explicit source lists,
assembly attributes, icons, manifests and resource nesting. An item, `DependentUpon` or designer
partner spelled in another case than the file on disk (`MaterialCheckBox.cs` for
`MaterialCheckbox.cs`) is matched to that file and rewritten in its casing, so the project also
builds on a case-sensitive file system; the report lists each fix. A WinForms project that also sets
`UseWPF` loses that property, which needs a Windows target framework; its XAML files and the C# files
that use WPF namespaces stay as they are, each listed in the report, until WPF import converts them (#491). Packages from `packages.config`
become package references. A reference the converted project cannot restore is never kept
silently: a package built on WinForms that targets .NET Framework or `net*-windows` only
(ComponentOne `C1.Win.*`, DevExpress, Telerik, Infragistics, Syncfusion, Krypton,
`System.Windows.Forms.DataVisualization` and other suites) is removed, and the report lists each
file that uses its namespaces at the first such line. A reference without a version, whose version
came from a `Directory.Packages.props` above the selected folder, gets that version written in; if
there is none, it is removed and reported. Check the report for custom targets, imports and assembly references
before building. An executable that names no manifest gets an `app.manifest` with the
Common-Controls 6.0 dependency and per-monitor v2 DPI awareness, which `EnableVisualStyles` and
`SetHighDpiMode` used to supply; one already in the folder is left alone. Conversion reads project XML without running the build steps.
before building. Conversion reads project XML without running the build steps. A wildcard
`AssemblyVersion("1.0.*")` turns deterministic builds off, as it needs.
A pre- or post-build event becomes a target that runs its commands on Windows only, and is reported: they are
written for the Windows command prompt.

Visual Studio .NET 2002 and 2003 projects (`<VisualStudioProject>` with `<CSHARP>` or `<VisualBasic>`, before
MSBuild) import directly, from their `.sln` (format 8.00), the `.csproj` or the `.vbproj` (`VisualStudioProject`). The `Settings`
attributes become properties (`AssemblyName`, `OutputType`, `RootNamespace`, `ApplicationIcon`,
`StartupObject`, the key file; empty ones are left out, build events are kept and reported), each
`Config` a property group for its configuration (`DefineConstants`, `AllowUnsafeBlocks`, warnings,
documentation file), each `File` an item with its build action, `SubType`, `DependentUpon` and `Link`,
references by assembly name become references without the hint into the .NET 1.x framework folder, and a
reference by project GUID a `ProjectReference` to the project in the imported tree with that GUID. COM
references and GUIDs not found are reported. A Visual Basic project also keeps its `Option` settings,
its project-wide `Imports` and its startup object for the [Visual Basic conversion](visual-basic-import.md).
From there the project converts like any legacy one. Its forms have no `.Designer.cs`; the converter's
split of single-file forms gives them one.

A form designed on .NET Framework ran in Microsoft Sans Serif 8.25 pt, the default font there; .NET
Core 3.0 changed the default to Segoe UI 9 pt. The form's `AutoScaleDimensions` (usually `6×13`) were
measured in the old font, so under any other font `AutoScaleMode.Font` scales the whole form, about
11 % wider and 15 % taller. When a project ran on .NET Framework (a project without an SDK, or an SDK
project whose first target framework is `net20` to `net481`), the importer writes that font out on
each form that does not set `Font` itself, as Microsoft's migration advice does with
`Application.SetDefaultFont`, and reports it as adjusted. That includes forms on a third-party base
such as `MetroForm`, which ran in the same default. A form derived from another form of the project,
and a user control, inherits the font from its base or from the form it sits on, as before. A per-form
assignment rather than an application-wide default keeps the toolkit's own default the platform
theme's, survives in the designer, and also covers forms in class libraries. Projects that already
target .NET are left alone.

Windows Forms scales a form the moment its `AutoScaleDimensions` or `AutoScaleMode` is set while its
layout is not suspended, and only what the form holds at that moment. A designer file without
`SuspendLayout()` therefore scales the form before it sets `ClientSize` and adds the controls, which
keep their designed pixels. A NativeForms form scales once, when it is first realized, so the importer
writes `this.PerformAutoScale();` after each of those two assignments where the form's own layout is not
suspended, and reports it as adjusted. A suspended layout still scales when the form opens.

### Third-party controls

Controls from vendor suites come in through mapping files, which name the toolkit type each vendor type
becomes and what happens to its members. The designer ships files for ScintillaNET, DockPanel Suite,
Krypton, ObjectListView and MetroFramework ([coverage](winforms-import-third-party.md)). Add your own to `.nativeforms/mappings` next to the
solution or project, to `NativeForms/mappings` in your profile, or name them with `--mapping`:

```sh
nativeforms-designer import Shop.sln --mapping vendor-grid.json
```

FastColoredTextBox is not mapped but ported: an application that uses the `FCTB` package, or one built from it, keeps
its code and its `FastColoredTextBoxNS` types, in C# and in Visual Basic, and references
[`Hawkynt.NativeForms.FastColoredTextBox`](controls/fastcoloredtextbox.md) instead. A solution that contains the
control's own source converts that source.

A converted project drops the suite's packages and gets those the file adds. A broken file stops the
import and names its file, line and column. Third-party types that no file maps are grouped per vendor
in the report, with the members the forms use. [The mapping-file reference](winforms-import-mapping-files.md)
describes the format.

### The toolkit packages of a converted project

A converted project references the versions of the toolkit's packages that were packed together with the designer that converted it,
for WinForms, WPF, WinUI, MAUI and WebForms projects alike. A release gives each package its own version before it packs them, and the
build of `NativeForms.Design` reads those versions from the project files of the ten packages and compiles them in. An importer
therefore writes code for exactly the packages it references. A nightly build is stamped the same way, but its packages are not
on nuget.org: they are among the files of the nightly, to be used as a local feed.

A designer built from a checkout has no such versions. It references the last released set, which `ToolkitPackages.cs` holds, and the
report says of a package that was never released that it is not on nuget.org yet. Code that uses a member added since that release
does not compile against it: pack the checkout into a local feed and set `ProjectImportOptions.PackageVersion`, one version for every
package, which wins over both. After a release, `dotnet test NativeForms.Design.Tests --filter TestCategory=NuGet` compares the set with
the newest versions on nuget.org and names every difference.

### Opening WPF, WinUI, MAUI and WebForms views

Use **File > Open** to select a solution, C# project or a single `.xaml`, `.aspx` or `.ascx`
file. The wizard fills in the source path. Choose the project to include related views and
helper code. A single view imports just the view and adjacent `.cs` file into a new project: `MainWindow.xaml.cs`, or
`MainWindow.cs` where that one has the view's class.

```sh
nativeforms-designer import Desktop.sln
nativeforms-designer import Mobile.csproj --out ConvertedMobile
nativeforms-designer import Views/MainWindow.xaml --no-build
nativeforms-designer import Orders.aspx --report orders.json
```

In the output, open `NativeFormsViews/<Name>.Designer.cs` to change the layout and
`NativeFormsViews/<Name>.cs` to edit the code. Run the new project with `dotnet run --project`
followed by its path. A project containing only user controls builds as a library.

A view is a XAML file with a window, a page or a user control as its root, or with `x:Class` and a panel or a control there, such
as `<Canvas x:Class="Shop.Pane">` (#1253). The latter becomes a user control of that class with the panel in it. It has the
panel's size with its margin, its data context and its `Loaded`; everything else stays with the panel. Code that uses the class as
the panel it was, as `Children.Add` does, is reported. Where an application has no window among its views, the report says so.
A WPF project without any view, whose windows are made in code or which has only styles, is left as it was, and the report lists its
files that use WPF. With `UseWPF` but no file that uses it, a project is converted without the property.

The importer reads XAML with [its own model](#the-xaml-model) and WebForms with Html Agility Pack. It maps common inputs,
labels, lists, grids, stacks, positions, simple text and checked state. An attribute and a property element
(`<Button.Content>`) mean the same. A text with parts in bold or links becomes one caption, and the report names the
parts. A member the conversion does not use has a report entry with its own line, and so does a definition of a row or
column. A view that is not well-formed is reported with its line and left out; the others are converted. Roslyn checks the
generated classes together with candidate methods and helper files. Compatible handlers can
run in the new app. Review them before starting it. Where the project's own namespaces or types have the name of one the
designer code uses, such as `Store.Point` or a class `Size`, that code says `global::System.Drawing.Point`, and the designer
keeps it so when it changes the value (#1200).

The code of a XAML view is the class `x:Class` names, with its namespace, in whatever files the project compiles (#1251):
`MainWindow.cs` counts as much as `MainWindow.xaml.cs`, and a class in several files brings the members of all of them. Where
several views name one class, as for platforms, and where a view names none, the file named after the view counts
alone. Other types in such a file go into `NativeFormsViews/<Name>.Types.cs`; one that does not compile is reported with
file and line.

Preprocessor directives before a member do not matter, and a member with whole `#if` and `#region` blocks in it is taken with
them (#1252). The code has to compile in both builds of the converted project, Debug and Release. Members with an `#if`
around them are reported with its line, those of a branch that is off too, and stay in the original file. An event whose
handler was not taken is reported with the place of the handler and the reason.

The original source stays alongside the
generated files. The original project is saved with the suffix `.csproj.original`. The new SDK
project uses an explicit compile list and NativeForms packages. Review any other dependencies,
build settings and assets you need to bring back.

Look in the report for unsupported controls represented by panels, original C# outside the
compile list, markup expressions, resources without a plain value and bindings. Navigation shells may
use buttons to open separate forms. Templates, CSS, browser links, master pages, ASP.NET server
events and postbacks need application-specific work. The sample checks on Linux used the
following snapshots.

| Source | Example |
|---|---|
| [WPF-Samples](https://github.com/microsoft/WPF-Samples/tree/0cf356469b29e246ba5d16589ed5ec3e59c88b45/Getting%20Started) | HelloWorld and SimpleLayout |
| [WindowsAppSDK-Samples](https://github.com/microsoft/WindowsAppSDK-Samples/tree/87e6982b5fad443a2918430b6802456efda7926b/Samples/AppLifecycle/RestartRegistration/cs-winui-packaged) | Six WinUI views and fallback navigation |
| [maui-samples](https://github.com/dotnet/maui-samples/tree/a04fa61c7102b925f889c2d9ece93f4f8ba2fef2/10.0/Apps/Calculator/src/Calculator) | Calculator, including the original arithmetic helper and button handlers |
| [AspNetDocs](https://github.com/dotnet/AspNetDocs/blob/cb9441a5ef5ac5cf006cee3ef602082a4fe47576/aspnet/config-builder/MyConfigBuilders/Default.aspx) | Standalone WebForms page |

### WPF layout

WPF measures what an element wants and arranges it in the room its panel gives it. `TableLayoutPanel` does the same with tracks,
so the panels of WPF and WinUI become tables (#481), and a converted window follows a resize:

| WPF | becomes |
|---|---|
| `Grid` | a table; `*` tracks are percent, `Auto` auto-sized, lengths absolute; `MinWidth`/`MaxWidth`/`MinHeight`/`MaxHeight` become `MinimumSize`/`MaximumSize`, `SharedSizeGroup` shares auto-sized tracks (a `*` track in a group becomes `AutoSize`), `Grid.IsSharedSizeScope` becomes `IsSharedSizeScope`, and `ShowGridLines` draws the lines |
| `StackPanel`, `VirtualizingStackPanel` | one column (or row, when horizontal) of auto-sized tracks and a last one for the room that is left |
| `DockPanel` | a table in which each docked child takes a row or column across what the children before it left; the last child gets the middle, or with `LastChildFill="False"` its edge |
| `UniformGrid` | a table of equal tracks; without `Rows` or `Columns` as many as WPF makes, `FirstColumn` moves the first child |
| `WrapPanel` | a wrapping `FlowLayoutPanel`, from the left unless `Orientation` says otherwise |
| `Canvas` | a `Panel`; `Right` and `Bottom` keep their distance to that edge where `Left` or `Top` is not set; `Panel.ZIndex` orders its children |
| `GridSplitter` | a [`TableLayoutSplitter`](controls/tablelayoutsplitter.md) with `ResizeDirection`, `ResizeBehavior` and the increments, at the right of its cell unless it is aligned; 5 px where it has no size. `ShowsPreview` is left out: the tracks follow the pointer |
| `Viewbox` | a `Viewbox` with `Stretch` and `StretchDirection`; its child keeps the size it wants |
| `Border`, `ScrollViewer`, `GroupBox`, a window | the child fills it; the child's margin becomes padding, and a child that is aligned gets a table of one cell |

A child stretches in its cell unless it is aligned (`HorizontalAlignment`, `VerticalAlignment`) or has a size of its own, which
centres it, as in WPF; that is its `Anchor`. `TextBlock` and `Label` fill the cell and align their text instead.
`MinWidth`, `MinHeight`, `MaxWidth` and `MaxHeight` become `MinimumSize` and `MaximumSize`.

`Visibility="Collapsed"` takes no space in an `Auto` track, a stack or a dock, also when the code hides the control later;
`Hidden` keeps the space it had, by a panel of that size around the control.

A table that has auto-sized tracks lays out as in Windows Forms (`CellLayout = WindowsForms`), so its children have an explicit
margin.

### WPF controls

[wpf-import.md](wpf-import.md) has every control and member. Those with parts of their own (#482):

| WPF | becomes |
|---|---|
| `Menu`, `ContextMenu`, `MenuItem`, `Separator` | `MenuStrip`, the control's `ContextMenuStrip`, `ToolStripMenuItem`, `ToolStripSeparator`; `InputGestureText` becomes the shortcut where its keys can be one, else the text beside the item; with a command, or keys the view binds itself, it is only that text, as in WPF |
| `ToolBar`, `StatusBar` | `ToolStrip`, `StatusStrip`; buttons, texts, combo boxes, text boxes and progress bars in them become items, anything else is reported |
| `TabControl`, `TabItem` | `TabControl`, `TabPage` with the content filling it |
| `TreeView`, `TreeViewItem` | `TreeView`, nested `TreeNode`s |
| `ListView` | with a `GridView` a `ListView` in details with its columns, else a `ListBox` |
| `DataGrid` | `DataGridView`; a column's `Binding` of one name becomes its `DataPropertyName`, stars share the width, `Auto` measures the cells |
| `Expander` | `Expander`, closed unless `IsExpanded` says otherwise |
| `Popup` | `Popup` component (takes no layout slot in its container) with `Child`, `IsOpen`, `Placement`, `PlacementTarget`, `StaysOpen`, `HorizontalOffset`, `VerticalOffset`, `Opened` and `Closed`; `PlacementMode.Custom` is reported |
| `RepeatButton` | `Button` with `RepeatDelay` (from `Delay`, clamped to `>= 0`) and `RepeatInterval` (from `Interval`, clamped to `>= 1`, defaulting to `50` ms when omitted) |
| `Slider`, `ScrollBar`, `ProgressBar` | `TrackBar`, `HScrollBar`/`VScrollBar`, `ProgressBar`; they count in whole numbers, and the report names a value that is none |

An access key (`_File`) becomes a mnemonic (`&File`), or goes where the control has none (`TabPage`, `Expander`). `ToolTip` texts go to
a `ToolTip` component, `IsDefault` and `IsCancel` to the window's `AcceptButton` and `CancelButton`, `AutomationProperties.Name` and
`HelpText` to the accessible name and description, `Loaded` of the window to `Load`. `MediaElement` and the ink controls become
a placeholder; `Checked` and `Unchecked` handlers are reported, because `CheckedChanged` comes for both.

### WPF shapes

The shapes become a [`ShapeBox`](controls/shapebox.md) (#488):

| WPF | becomes |
|---|---|
| `Rectangle`, `Ellipse` | `Kind`; `RadiusX` and `RadiusY` are `CornerRadiusX` and `CornerRadiusY` |
| `Path` | `Kind = ShapeKind.Path` with the text of `Data` as it is written |
| `Line`, `Polyline`, `Polygon` | a path through their points |
| a geometry written as elements | the same path as text: `PathGeometry` with its figures and segments, `GeometryGroup`, `LineGeometry`, `RectangleGeometry`, `EllipseGeometry` |
| `Fill` with a colour, `LinearGradientBrush` or `RadialGradientBrush` | `FillColor`, or `Fill` with the same points, stops and `SpreadMethod` |
| `Stroke`, `StrokeThickness`, `StrokeDashArray`, `StrokeLineJoin`, `StrokeStartLineCap` | `StrokeColor`, `StrokeThickness`, `DashPattern`, `StrokeJoin`, `StrokeCap` |
| `Stretch` | `Stretch` |
| `Opacity` of the shape and of its brushes | the alpha of its colours |

- **Size.** Without `Width` and `Height` a path is as large as its points reach, as in WPF. In a `Canvas` the control covers only what the path
  shows, and `Origin` is where that begins, so a path in a corner of a large canvas does not lie over everything else.
- **Brushes in resources** work as written at the shape. A solid one stays its constant in `AppResources`; a gradient is written at each shape.
- **Reported**: other brushes (`ImageBrush`, `DrawingBrush`, `VisualBrush`), combined geometries, transforms of a shape, a brush or a
  geometry, an outline with a gradient (it gets the first colour), ends of a line that differ, `StrokeDashCap`, `StrokeDashOffset`,
  `StrokeMiterLimit`, and `MappingMode="Absolute"` on a shape without a width and a height. Gradients of other elements are reported too.

### WPF texts

A `TextBlock` and a `FlowDocument` have parts with formats of their own (#489). What they become depends on what is in them:

| WPF | becomes |
|---|---|
| a `TextBlock` with one format, written on it or on its parts | `Label` with that font and colour |
| a `TextBlock` with a `Hyperlink`, or a `Label` with one in it | `LinkLabel`, a link for each `Hyperlink`; it has one font, so the report names the parts with another format |
| a `TextBlock` with several formats | `RichTextBox`, read-only, without a frame, a tab stop and scroll bars |
| `FlowDocument` in a `RichTextBox` | its `Rtf` |
| `FlowDocumentReader`, `FlowDocumentScrollViewer`, `FlowDocumentPageViewer` | read-only `RichTextBox`; `Zoom` is the `ZoomFactor`, pages become one that scrolls |
| `AccessText` | `Label` |

- **Formats**: weight, style, size and family of the font, `Foreground`, `Background`, `Underline` and `Strikethrough`, handed on to the parts inside.
  One that is bound or follows the theme is reported.
- **Bindings**: those of the element itself are converted ([WPF data bindings](#wpf-data-bindings)), also where it became a `LinkLabel` or a
  `RichTextBox`. One of a part, such as the `Text` of a `Run` or the `NavigateUri` of a link, is reported (#484).
- **Links**: `NavigateUri` is the link's `LinkData`. A handler of `RequestNavigate` or `Click` becomes one of `LinkClicked`, in which `e.Uri` is the
  address of the link and `e.Handled` goes. A label has one event for all of its links, so handlers that differ are reported. A web or
  mail address without a handler opens in the browser; in a WPF window nothing would happen. A page is reported (#490).
- **Documents**: paragraphs with alignment, indent and the margins at the sides, sections, lists with bullets, numbers, letters and roman numbers. A viewer
  has an empty line where WPF keeps a distance between two blocks; a text that is edited has none. A table becomes lines with its cells
  at tab stops, a figure or floater follows its paragraph; both are reported, and so is a link, which a document only shows.
- **Controls in a text** and parts with a name, which code would look for, are reported.
- **`TextWrapping`** makes a label with a width as high as its lines, and a `TextBox` `Multiline`; one with `AcceptsReturn` that does not wrap has no `WordWrap`.
  A label breaks a text that does not fit also without it. `TextTrimming` is `AutoEllipsis`.
- **`Label.Target`** is the label's `MnemonicTarget`: Alt and the letter go there, wherever it is in the tab order.

### WPF images

The pictures of a view stay the files they are (#492). Each goes into the program as it is, and `NativeFormsViews/AppImages.cs` reads
it when it is first needed, once for all controls that show it:

```csharp
internal static AnimatedImage Logo => field ??= Read("Images/logo.png");

this.logo.SizeMode = PictureBoxSizeMode.Zoom;
this.logo.Image = AppImages.Logo;
```

| WPF | becomes |
|---|---|
| `Image` with a `Source` | `PictureBox`; `Stretch` is the `SizeMode`: `Uniform` is `Zoom`, `Fill` is `StretchImage`, `None` is `CenterImage`, or `Normal` where the picture is larger than its box |
| an `Image` in a `Button`, `CheckBox`, `RadioButton` or `Label`, alone or with a text in a `StackPanel`, `WrapPanel` or `DockPanel` | `Image`, `Text` and `TextImageRelation` of the control |
| `MenuItem.Icon`, an `Image` in the header of a menu item or in a button of a `ToolBar` | `Image` of the item, in the size the bar has for its icons |
| `Window.Icon` | `Form.Icon` |

- **Addresses**: a path beside the view, `/Images/a.png`, `/Store;component/…`, `pack://application:,,,/…`, `ms-appx:///…` of WinUI, in an attribute, a
  `BitmapImage`, a resource or a style, and the name a linked file has in the project. Upper and lower case do not matter, as on
  Windows. A web address of an `Image` is its `ImageLocation`.
- **Size**: an `Image` without one gets what WPF gives it, by the shape of the picture, its resolution and the room it has. In a room
  that is as large as what is in it, that is the size when the window opens; it does not follow a resize.
- **Formats** are those of `ImageDecoder`: PNG, JPEG, BMP, GIF, ICO. Of an animation the first picture shows, as in WPF.
- **Names** in `AppImages` are those of the files; a number tells apart two of one name, and `AppImages2` is the class where the project has the word already.
- **Reported** with line and reason: a file that is missing, in another assembly, beside the program (`siteoforigin`) or of another format;
  `UniformToFill`, which shows the whole picture here; `StretchDirection`; a part or a rotation of a bitmap; a picture on a button whose
  size there is not that of the file, since a button does not scale its image. Drawings (`DrawingImage`) and `ImageBrush` are #488, and a bound `Source` is #484.
- **Code** that sets `Source` is reported (#491). The design view does not run `AppImages` and shows the box without its picture.

### WPF styles and resources

The import resolves styles and resources itself (#483); it reads App.xaml, the dictionaries it merges and the resources of the
views, and runs nothing. Each element gets the values as if they were written on it:

- **Which style** an element has is WPF's choice: the one `Style` names, else one without a key for exactly its type, looked for
  from the element outwards to the application. A style for a base class needs its key. `BasedOn` is followed, also
  `{StaticResource {x:Type Button}}`; the nearest setter counts, and whatever the element sets itself beats the style, also a
  default or a binding.
- **Dictionaries** are merged by relative path, `/Styles/A.xaml`, `/Store;component/…`, `pack://application:,,,/…` or WinUI's `ms-appx:///…`; own keys
  come before merged ones, later files before earlier ones. One of another assembly is reported.
- **Values** come from `StaticResource`, `DynamicResource` and WinUI's `ThemeResource`: styles, colours, solid brushes, numbers,
  lengths, distances and texts. A `StaticResource` before its definition fails in WPF, and the report says so.
- **`Background` and `Foreground`** of one solid colour become `BackColor` and `ForeColor`. The toolkit hands both on to what is
  inside, as Windows Forms does, while in WPF a field or a button keeps its own; the import gives those the theme's colour back.
- **Colours of the system** (`SystemColors`, and the keys of the Fluent themes such as `TextFillColorPrimaryBrush`) follow the
  toolkit's theme: a generated `ApplyThemeColors` takes them from `ITheme` when the view loads and when the theme changes. The
  design view does not run it and shows the default colour. Nothing is written where the control has that colour anyway.

**Named resources stay one place to edit** (#1192). Each colour, brush, number, length, distance and text with a key that a view
takes becomes a constant in `NativeFormsViews/AppResources.cs`, and the views refer to it:

```csharp
internal static readonly Color Deep = Color.FromArgb(16, 32, 48);
internal static readonly Color Face = Deep;    // <SolidColorBrush x:Key="Face" Color="{StaticResource Deep}"/>
internal const float Body = 12F;               // a font size of 16 pixels, in points

this.save.BackColor = AppResources.Face;       // also when a style's setter names the resource
```

- A constant has the value as the control takes it: points for a font size, `&Save` for a caption `_Save`. A resource two
  kinds of member take in different forms has one constant for each (`Tip`, `Tip2`).
- The names are the keys, without what C# does not allow in them (`accent.brush` is `AccentBrush`); a number tells apart two
  resources of one name. A project that has the word `AppResources` already gets `AppResources2`.
- Two resources with the same colour stay two constants, and a control keeps its own where its container has the other one.
- The view has a plain value where it is computed with another (a padding and the thickness of its border), in the parts of a
  text (the colour of a `Run`, every size in a `RichTextBox`) or where it is none of these (an alignment, a visibility). The report names each such resource with the first place. Positions and sizes the
  import derives from a value, such as the room in a star column, do not follow it either.
- A `DynamicResource` that code replaces at run time stays reported, with its constant: the toolkit has no lookup at run
  time, so that code has to set the properties of the controls.
- Fonts have no family here (#492), only their size.

[Named constants on the surface](#named-constants-on-the-surface) says how the designer reads them. What a style's setter has
without a resource is a plain value on each element; the report says once per project how many styles went to how many
elements. It also has every setter that an element of the style does not take, once, with the issue
for it: templates (#486), triggers (#487), gradients, images and borders (#488); and each line of code that replaces a resource at
run time.

### WPF data bindings

A `{Binding}` becomes one `BindPath` statement at the end of `InitializeComponent` (#484), typed and compiled, without a lookup
by name at run time ([mvvm.md](mvvm.md#a-path-of-any-length--bindpath)):

```csharp
this.nameBox.BindPath<TextBox, global::Store.MainViewModel, string>("Customer.Name", [s => s.Customer], s => s.Customer.Name, (c, v) => c.Text = v,
      BindingMode.TwoWay, (s, v) => s.Customer.Name = v, c => c.Text, update: DataSourceUpdateMode.OnValidation);
```

- **The type of the data context** is that of the nearest element that has one: an object written in place, a resource,
  `{x:Static}`, a binding to a part of the context around it; else what the code assigns to `DataContext`, also from another class or
  by `GetRequiredService<T>()`; else `d:DataContext`; for the view at last its own member `ViewModel`. The code keeps setting the
  context; a context of another type counts as none.
- **A path** is looked up name by name in that type. It follows each object on it that has `INotifyPropertyChanged`. While it leads
  nowhere, the control has `FallbackValue` or WPF's default.
- **Sources**: the data context, `ElementName`, `RelativeSource` with `Self` and `FindAncestor`, `Source` with a resource or
  `{x:Static}`. At another element a path starts with a member in the table below, or with `DataContext`; at the window also with a
  property of its class, which then keeps its `INotifyPropertyChanged`.
- **Direction and time** are WPF's: `Mode` and `UpdateSourceTrigger`, and without them the default of the property. `LostFocus`
  becomes `OnValidation`. Only an edit is written. An edit that cannot be converted leaves the source as it is.
- **Values**: `StringFormat`, `TargetNullValue`, `FallbackValue`, `Converter` with its parameter and culture. Numbers and dates are
  written and read in the culture WPF uses, en-US, unless the project overrides `LanguageProperty`: `NativeFormsBindings.Culture` is the
  one place to change that.
- **Converters** of the project run as they are. `NativeFormsViews/WpfTypes.cs` has the few types of WPF they are written against
  (`IValueConverter`, `Visibility`, `Binding.DoNothing`), and `NativeFormsBindings` one object of each. `BooleanToVisibilityConverter` needs none.

| WPF | bound to |
|---|---|
| `Text` of `TextBox`, `TextBlock`, `ComboBox`; `Content`, `Header`, `Title` that are texts | `Text` |
| `IsChecked`, `IsExpanded`, `IsReadOnly`, `IsEnabled` | `Checked`, `Expanded`, `ReadOnly`, `Enabled` |
| `Visibility` | `Visible`; `Hidden` gives up its place as `Collapsed` does |
| `Value`, `Minimum`, `Maximum` | the same, in whole numbers; the rounded value is not written back |
| `SelectedDate` of `DatePicker` | `Value`; the control shows today where there is no date |
| `ItemsSource` of `ListBox` and `ComboBox`, with `DisplayMemberPath` and `SelectedValuePath` | `DataSource`, without selecting the first item, with `DisplaySelector` and `ValueSelector` |
| `SelectedItem`, `SelectedValue`, `SelectedIndex` | the same |

The report names every other binding with its line and the reason: a name its type does not have, an index or attached property in
the path, a type the property does not take. Still open in #484: `MultiBinding` and `PriorityBinding`, validation
(`ValidationRules`, `ValidatesOn…`), the current item of a collection, the rows of a `DataGrid` and a `GridView`, `CollectionViewSource`, bindings of menu and bar items
other than commands and in styles, and view models whose properties a source generator writes. The designer shows the statements read-only.

### WPF commands

A command becomes the same property here, and what answers it a registration on the same element (#485), on the toolkit's own routed
commands ([mvvm.md](mvvm.md#routed-commands)):

```csharp
this.saveItem.Command = Hawkynt.NativeForms.ComponentModel.ApplicationCommands.Save;
this.keyBinding.BindPath<Control, global::Store.MainViewModel, System.Windows.Input.ICommand>("SaveCommand", [], s => s.SaveCommand, (c, v) => this.keyBinding.Command = v);
this.GetInputBindings().Add(this.keyBinding);
this.GetCommandBindings().Add(new Hawkynt.NativeForms.ComponentModel.CommandBinding(Hawkynt.NativeForms.ComponentModel.ApplicationCommands.Save, this.OnSave, this.CanSave));
```

| WPF | becomes |
|---|---|
| `Command`, `CommandParameter`, `CommandTarget` of buttons, menu items and the buttons of a tool bar | the same; the binding is one of [WPF data bindings](#wpf-data-bindings), an item has the data context of its menu |
| `ApplicationCommands.Copy`, `Copy`, `NavigationCommands.Refresh` | the command of that name, with WPF's text and keys |
| `{x:Static local:Commands.Exit}`, `local:Commands.Exit`, a `RoutedUICommand` among the resources | that of the project |
| `CommandBinding` with `Executed` and `CanExecute` | an entry in `GetCommandBindings()` of the element |
| `KeyBinding`, `MouseBinding` | an entry in `GetInputBindings()` of the element, which works while the focus, or the click, is in it |
| a `MenuItem` without `Header` or `InputGestureText` | shows the text and the first key of its routed command |

- **Order**: the parameter and the target come before the command, and the command bindings last, so that no method of the view is asked
  before the view is complete.
- **Code of the project** keeps WPF's names: `NativeFormsViews/WpfCommands.cs` has `CommandManager.RequerySuggested`, `RoutedUICommand`,
  `KeyBinding`, `KeyGesture`, `Key`, `ModifierKeys` and the event types on top of the toolkit's. `CommandBindings` and `InputBindings`
  of the view's own class work as well.
- **Reported** with line and reason: a command that is not found or is none; `ComponentCommands`, `EditingCommands`, `MediaCommands` and
  those of single controls such as `Slider.IncreaseSmall`; `PreviewExecuted` and `PreviewCanExecute`; the Windows key and the click of
  the wheel; `IsEnabled` beside `Command` on a button, which is enabled while the command can run; the command of a `Hyperlink`; the gestures of a command among the
  resources; the bindings of an item with a `DataContext` of its own; handlers whose code does not compile.

### WPF code

The methods, fields and properties of a view's class go into the converted one with the toolkit's names for those of WPF (#491):

| WPF | becomes |
|---|---|
| `MessageBox.Show` with `MessageBoxButton`, `MessageBoxImage`, `MessageBoxResult` | the same with `MessageBoxButtons`, `MessageBoxIcon`, `DialogResult`; a default answer becomes the number of its button |
| `OpenFileDialog`, `SaveFileDialog`, `OpenFolderDialog` of `Microsoft.Win32` | `OpenFileDialog`, `SaveFileDialog`, `FolderBrowserDialog` |
| `dialog.ShowDialog() == true` | `dialog.ShowDialog() == DialogResult.OK`; where the `bool?` itself is used, a comparison in its place |
| `DialogResult = true`, `false`, `null` in a window | `DialogResult.OK`, `.Cancel`, `.None` |
| `Application.Current.Shutdown()` | `Application.Exit()`, with the exit code in `Environment.ExitCode` |
| `Application.Current.MainWindow`, `.Windows` | the first of `Application.OpenForms`, all of them |
| `Dispatcher.Invoke`, `BeginInvoke`, `InvokeAsync`, `CheckAccess`, also of an element or the application | those of the control, and `InvokeRequired` |
| `DispatcherTimer` | the class of that name in `NativeFormsViews/WpfThreading.cs`, on the toolkit's `Timer` |
| `Keyboard.Modifiers`, `Keyboard.Focus(x)`, `Mouse.GetPosition(x)` | the same by `WpfCommands.cs`, `x.Focus()`, `x.PointToClient(Control.MousePosition)` |
| `Keyboard.IsKeyDown` for Shift, Ctrl and Alt | `Control.ModifierKeys`, which does not tell left from right |
| `SystemParameters`: the sizes of the screens, `WorkArea`, `HighContrast`, the distance of a drag | `SystemInformation` |
| `RoutedEventArgs`, `TextChangedEventArgs`, `SelectionChangedEventArgs` and their handlers | `EventArgs`, `EventHandler`; `e.Source` and `e.OriginalSource` are `sender` |

Members of elements have the names of the control the element became. The type of an element comes from the view, from a cast, or from
the declaration of a variable:

| WPF, in code | becomes |
|---|---|
| `Content` of a label, button, check box or radio button, `Header` of a group box, expander, tab or menu item | `Text`, with the access key as a mnemonic; what is no text is written as WPF shows it, by `NativeFormsViews/NativeFormsElements.cs` |
| `Title`, `Topmost`, `WindowState.Maximized` | `Text`, `TopMost`, `FormWindowState.Maximized` |
| `IsChecked` of a check box, radio button, toggle button or menu item | `Checked`, compared and converted as the `bool?` was; `CheckState` where a check box has three states |
| `Visibility` set to or compared with `Visible`, `Hidden`, `Collapsed` | `Visible` |
| `IsEnabled`, `IsVisible`, `IsFocused`, `IsReadOnly`, `IsExpanded`, `IsThreeState`, `IsCheckable`, `Password`, `DisplayMemberPath`, `SelectedValuePath` | `Enabled`, `Visible`, `Focused`, `ReadOnly`, `Expanded`, `ThreeState`, `CheckOnClick`, `Text`, `DisplayMember`, `ValueMember` |
| `ItemsSource = list` of a list or combo box | `SetDataSource(list, false)`, which selects nothing |
| `Background`, `Foreground` set to one of `Brushes`, a `SolidColorBrush` of a colour without transparency, or `null` | `BackColor`, `ForeColor` |
| `Children` of a panel: `Clear`, `Remove`, `RemoveAt`, `Contains`, `IndexOf`, `Count`, an index, `foreach` | `Controls` |
| `Children.Add` of a named `StackPanel`; of a `WrapPanel` or `Canvas` | a new row or column of the table, by `NativeFormsElements`; `Controls.Add` |
| `Canvas.SetLeft`, `SetTop`, `GetLeft`, `GetTop` | `Left`, `Top` |
| `new TextBlock()`, `Label`, `Button`, `CheckBox`, `RadioButton`, `TextBox`, `PasswordBox`, `ListBox`, `ComboBox`, `MenuItem`, with an initializer or without | the control, as large as its text unless the code sets its size |
| `SelectionChanged +=` of a list, combo box or tab control; `Loaded`, `ContentRendered`, `Closing`, `Closed` of the window | `SelectedIndexChanged`; `Load`, `Shown`, `FormClosing`, `FormClosed` |
| the types `TextBlock`, `ToggleButton`, `MenuItem`, `StackPanel`, `UIElement`, `Window` and so on, in casts and declarations | `Label`, `CheckBox`, `ToolStripMenuItem`, `TableLayoutPanel`, `Control`, `Form` |

- **Usings** of the file come along, and with them the global ones of the project and its `Using` items, so `Process`, `CultureInfo` and the project's own types are found; those of WPF and of namespaces that
  are not there go. Where the toolkit has a type of the same name, as `Timer`, an alias names the one the code meant.
- **Names of the file's own** win: a field called `Dispatcher` stays what it is.
- **What differs**: an event does not go on to the parents, so `e.Handled = true` is left out. Work for the dispatcher runs in its order,
  and the report names a `DispatcherPriority` other than `Normal` and `Send`. A `FormClosing` that cancels also stops `Application.Exit()`.
  `OpenForms` has a window once it is shown, so `MainWindow` is `null` in the constructor of the first one.
  `Visible` is also false while something around the control is hidden, where `Visibility` only tells its own state. `Hidden` from code
  leaves no gap in a panel, which the report says.
- **Not guessed**: an element whose type is not known; a test (`is`, `as`) for a type that shares its control with another one in the view or the
  file, as `Grid` and `StackPanel`; the content of a button that has more than a text; the colour of a control that follows the theme;
  a `Visibility` in a variable; `Children.Add` of a `Grid` or `DockPanel`, whose cell the code does not say there; panels made in code.
- **Reported** with the line of the member, which stays in the original file: whatever does not compile then, as the cases above, other keys of
  `Keyboard.IsKeyDown`, `Mouse.Capture`, `e.AddedItems`, `Application.Current.Resources` and dependency properties.
- **Other files** of the project are compiled as they are, with the types of `WpfTypes.cs`, `WpfCommands.cs` and `WpfThreading.cs`.

### WPF coverage

[wpf-import.md](wpf-import.md) lists what the import does with each WPF element, markup extension, value converter and
member (#480), and ranks the open ones by their use in 5,931 XAML files of Microsoft's samples. It is generated from
`WpfMapping`, the table the import itself takes its controls from; an issue that converts more adds rows to it. Tests hold
the table to WPF's reference assemblies and to what the import really reads, and `WpfCoverage.baseline` ratchets the result
as `WinFormsCoverage.baseline` does. In the report, a placeholder names the issue that has the element, and what stays out
for good (3-D, XPS pages, rendering hints) says why.

`NATIVEFORMS_XAML_SAMPLES=<folder>` makes `WpfMappingTests` count the samples again; the folder has clones named `wpf`,
`winui`, `uwp`, `maui` and `xf`. The counts and commits are in `WpfSamples.txt`.

### The XAML model

The WPF, WinUI and MAUI imports share one reader (`Import/Xaml`, #479). It reads a file as data: it loads no type,
creates no object and evaluates no extension. This section is its specification.

**Input.** `XmlReader` with DTDs prohibited and without a resolver, so no entity reaches another file. A file that is
not well-formed XML, has a DTD, or nests deeper than 150 elements gives a report entry with file and line; it never
ends the import.

**Nodes.** Every node has its line and column in the file.

| Node | What it is |
|---|---|
| object | An element, or a markup extension in braces. Both forms of `x:Static` give the same node. Has a type (namespace, name, type arguments) and members |
| member | *Own* (`Content`), *attached* (`Grid.Row`, with its owner) or *directive* (`x:Name`, `x:Key`, `x:Class`, `x:Uid`, `xml:space`), and its values. The attribute, the property element and the implicit content give the same member |
| text | A string |

`Owner.Member` is an own member where the owner is the element's type or one of its base types and does not declare it
as attached. Children without a property element go to the type's content property, or are the items of a collection
or dictionary. Where a collection wraps text, as inlines do in a `Run`, the text is such an object, marked as implicit.

**Extensions.** An attribute value that starts with `{` is an extension; `{}` escapes it. Arguments without a name get
the name the extension gives them: `{Binding Title}` has a `Path`, `{x:Type Button}` a `TypeName`. Values nest and take
quotes and backslashes; a comma ends a value, except inside the parentheses of an `{x:Bind}` function call. An extension
that does not parse stays text and is reported, as does one with an argument without a name after a named one, which
only MAUI takes. MAUI reads a quoted value as text even where it starts with a brace.

**Whitespace.** Runs of whitespace are one space, and none is left at the start and end of the content, nor next to an
element that swallows it (`LineBreak`). Text of nothing but whitespace is dropped, unless the collection keeps it
between two elements (inlines do). A line break with one more whitespace character between two East Asian characters
disappears, as in WPF. `xml:space="preserve"` keeps everything in a text with other characters. MAUI trims each text.

**Markup compatibility.** Members and elements of a namespace in `mc:Ignorable` that the import does not know are kept
apart from the others, those of the design-time namespace (`d:`) always. So are names whose WinUI condition asks for an
older system (`IsApiContractNotPresent`); a condition that asks for a newer one holds. `mc:ProcessContent` reads the children of
such an element in its place. `mc:AlternateContent` gives the first choice whose required namespaces are all known,
else the fallback; the other branches are left out. What is in an `x:XData` or `x:Code` is data, and its names are not checked. A namespace in `mc:MustUnderstand` that is not known is reported.

**Values.** A member's text is read by the type the dialect gives the member. A text the type does not take is
reported with its line and never becomes a default. Differences between the dialects:

| | WPF | WinUI, UWP | MAUI, Xamarin.Forms |
|---|---|---|---|
| Thickness `1 2` | left/right 1, top/bottom 2 | as WPF | top/bottom 1, left/right 2 (`1,2` is as WPF) |
| Thickness `1 2 3 4` | left, top, right, bottom | as WPF | top, right, bottom, left (`1,2,3,4` is as WPF) |
| Corner radius `1,2,3,4` | top left, top right, bottom right, bottom left | as WPF | top left, top right, bottom left, bottom right |
| Color | names, `#RGB`, `#ARGB`, `#RRGGBB`, `#AARRGGBB`, `sc#` | without `sc#` | without `sc#`, with `rgb()`, `hsl()` and `hsv()`, each with an `a` form too |
| Length units | `px`, `in`, `cm`, `pt` | `px` | none |
| Own members | | | `FontSize` also takes the named sizes, `AbsoluteLayout.LayoutBounds` also `AutoSize` |

**Dialects.** The root's namespace decides: the MAUI and Xamarin.Forms addresses for MAUI, the presentation address for
WPF, or for WinUI where the file declares a `using:` namespace. The caller can say which one the project uses; a root
in another dialect's namespace keeps its own. The tables in `Import/Xaml/Types` name the types with their base types, content properties, members, events and enumeration
values. `tests/xaml-model/types` writes them from the frameworks' assemblies.

**Unknown names.** An unknown element or member is kept with its position and its children, and reported.

`tests/xaml-model/oracle` answers the cases of `tests/xaml-model/cases.txt` with WPF's own XAML reader and type
converters; `XamlOracleTests` compares the model with the answers.

### Repeating the sample conversions

Run `python tests/import-corpus/run.py` from the repository root with .NET 10 and Python 3.10+
installed. Linux needs GTK 3 and `xvfb-run`. Use `--headless` to skip native windows on a development
machine. The script downloads the selected source and licence files, verifies each SHA-256 against
[`sources.json`](../tests/import-corpus/sources.json) and copies only those files into a temporary
directory. It builds the converted projects, so review new inputs and build targets before changing
the pins. The cache holds input bytes indexed by digest.

The converted projects build against this tree, not the released packages. The script first packs
Core, the backends, `Hawkynt.NativeForms.WinForms` and, once it exists, `Hawkynt.NativeForms.Charting`
as `0.0.0-corpus` into `artifacts/import-corpus-packages` (`--packages` picks another folder), once per
run. The converter writes that version through `ProjectImportOptions.PackageVersion`, and a generated
`NuGet.config` restores every `Hawkynt.NativeForms` package from the local feed into a restore cache
in the same folder. Each run replaces the toolkit packages in that cache and keeps the others.
A member mapped in the same change therefore compiles before its package is released. Without
`PackageVersion` the converter references [the packages released with it](#the-toolkit-packages-of-a-converted-project).

The thirteen inputs are the five markup examples above, the following MIT-licensed WinForms examples, and five
samples of the repository's own under `tests/import-corpus/local` for the shapes those lack.

| Source | Coverage |
|---|---|
| [dotnet/samples](https://github.com/dotnet/samples/tree/0548526c92d9ade7f272bf53fbd9c04fc2618688/upgrades/matching-game-netframework/winforms/cs) | Matching Game, a legacy solution with two projects, a timer and a table of clickable labels |
| [dotnet/samples](https://github.com/dotnet/samples/tree/0548526c92d9ade7f272bf53fbd9c04fc2618688/windowsforms/datagridview/CSWinFormDataGridView) | Five DataGridView forms, including custom columns, paging and editing controls |
| [dotnet/winforms](https://github.com/dotnet/winforms/tree/c8840f65ffd8f5d07f72baad37d0b470cf9ef31f/pkg/Microsoft.Dotnet.WinForms.ProjectTemplates/content/WinFormsControlLibrary-CSharp/net6.0) | UserControl class library template |
| `local/controls/Shapes` | A control library: a `Button` and a `TextBox` subclass and a `Control` with overrides, extra properties and designer attributes |
| `local/composite/AddressBook` | A user control with its own `.Designer.cs`, `Load` and categorized properties, hosted on a form |
| `local/inherit/Editor` | A base form with private and protected controls and a derived form that edits the inherited ones |
| `local/fctb/Snippets` | A C# application that uses the `FCTB` package: a code editor with its own style, folding, auto-completion, hints, a document map and the export to HTML |
| `local/fctb/SnippetsVb` | A Visual Basic application that uses the `FCTB` package: highlighting, folding, auto-indent and bookmarks |

These thirteen inputs form the core set, which CI runs on every change. The script checks all 23 converted
forms and user controls on each host. Linux and Windows also run the
designer smoke test on a copy, capture the form before editing and verify save and reopen. macOS
uses the managed renderer. Find the PNGs, full migration reports and `actual.txt` files under
`artifacts/import-corpus`. A changed baseline names the affected file, item, outcome and count.
Review the change and any rendering differences before copying an improved `actual.txt` to
`tests/import-corpus/baselines/<sample>.txt`. The comparison counts mapped statements once when
there is an extra compatibility note. The full reports retain those notes and platform-specific
compiler warnings. These checks cover migration and designer replay. They do not exercise databases,
server-side behavior or every other application dependency.

A baseline records what happens, not only what works: the build result (`build | Succeeded` or
`Failed`) with each compiler error, the number of forms, a form that does not open (`open | Failed`),
throws (`exception | <type>`) or has a parse diagnostic, every placeholder the scene shows, and an input
the importer refuses (`import | <exception>`). For WinForms inputs it also lists the WinForms types each
original form creates (`source | Button`, plus the `Form` or `UserControl` root) and the mapping row of
every designer member the converted form sets. A sample that fails today is therefore part of the
corpus too, and the baseline changes the day it improves.

#### The wide set

`python tests/import-corpus/run.py --set wide --headless` runs 34 more real-world WinForms projects,
one or more per control family and import feature (#478). CI runs them on Linux with the managed
renderer on every pull request and in the merge train, beside the test matrix (#623), with
`--regressions-only`: a wide sample fails only when a build that succeeded fails, the sample no longer
converts at all, a form no longer converts (compared by file; `NotCompiled` in `ImportCorpusTests` names forms the
source project removes from its build), or a form its baseline knows no longer opens or throws. Every other
difference is drift: the run lists it in the job summary and in `artifacts/import-corpus/<sample>/drift.txt`
and passes. The attention and diagnostic rows move both ways when one error unmasks another, and two
importer changes that each match the baseline produce a third outcome together, so an exact comparison
would let only one importer change into a merge-train batch at a time. A pull request therefore does not
commit wide baselines; after each landing `generate.yml` runs the wide set on main with
`--regressions-only --write-baselines`, which copies each `actual.txt` over its baseline only when the run
passed, and commits the refreshed baselines with the coverage document derived from them. The core set
stays exact everywhere, and the scheduled `import-corpus-wide.yml` workflow repeats the wide run weekly
with the exact comparison, so main's baselines falling behind shows there. Together with the core set they take about ten minutes on a developer machine, and a native
capture of every one of their forms would add more than that again. `--set all` runs both sets, and `--sample <name>` (repeatable) picks samples by name. To pin a
new source, run `tests/import-corpus/pin.py <owner/repo> <commit> <folders…> --license <SPDX>
--license-file <file> --set wide`; it lists the tree at that commit and writes each file's SHA-256.
Add a `Wide(...)` case to `ImportCorpusTests` and run the sample
(`--set wide --headless --regressions-only --sample <name>`). Its baseline is not committed with it: wide
baselines are generated files (`.github/generated-files.txt`), a sample without one has nothing to regress
from, and `generate.yml` writes it on main after the landing.

| Sample | Source and licence | Family or feature | Today |
|---|---|---|---|
| `controls` | [dotnet/winforms](https://github.com/dotnet/winforms/tree/c8840f65ffd8f5d07f72baad37d0b470cf9ef31f/src/test/integration/WinformsControlsTest) (MIT) | Every control family: menus, tool strips, MDI, dialogs, lists, trees, grids, charts, splitters, scrolling | import refused (InvalidDataException) |
| `charts` | [dotnet/winforms-datavisualization](https://github.com/dotnet/winforms-datavisualization/tree/022f396f0561532c58d3af6f16cba8daa4386ce6/sample/ChartSamples) (MIT) | DataVisualization chart samples | import refused (DecoderFallbackException) |
| `docking` | [dockpanelsuite/dockpanelsuite](https://github.com/dockpanelsuite/dockpanelsuite/tree/577d5b8b85b27c0bcb48c885fed56eba31ed3bcc) (MIT) | MDI docking on .NET Framework 4.6.2 with a custom control library | 11 forms, build fails |
| `localized` | [ravibpatel/AutoUpdater.NET](https://github.com/ravibpatel/AutoUpdater.NET/tree/b3be7f28e6d4df0c4b383939b846f798eeb18187/AutoUpdater.NET) (MIT) | Forms in a multi-targeted library, localized into many cultures | 3 forms, build fails |
| `darkui` | [RobinPerris/DarkUI](https://github.com/RobinPerris/DarkUI/tree/4f4a491dccaeba194f9c722a401ab60139d3554a) (MIT) | Owner-drawn control library and its example | 11 forms, build fails |
| `material` | [IgnaceMaes/MaterialSkin](https://github.com/IgnaceMaes/MaterialSkin/tree/7c7634cf0873b829401f36fbe03c92f4a5da2dae) (MIT) | Owner-drawn themed controls and form inheritance | 1 form, build fails |
| `ookii` | [ookii-dialogs/ookii-dialogs-winforms](https://github.com/ookii-dialogs/ookii-dialogs-winforms/tree/2170af666425e39e719dd57d034fd080a1c6f9f9) (BSD-3-Clause) | Task, progress, credential and folder dialogs | 6 forms, build fails |
| `fctb` | [PavelTorgashov/FastColoredTextBox](https://github.com/PavelTorgashov/FastColoredTextBox/tree/601cde39971d763d0164479c525370faaaffa2da) (LGPL-3.0-only) | A .NET Framework owner-drawn editor control and its sample forms, in C# and VB.NET | 53 forms, build fails |
| `fctb-package` | The same repository's `Tester` (LGPL-3.0-only), its project reference replaced by the `FCTB` package | The control as a package, ported by the toolkit | 42 forms, build succeeds |
| `fctb-package-vb` | The same repository's `TesterVB` (LGPL-3.0-only), its project reference replaced by the `FCTB` package | The control as a package, in Visual Basic | 23 forms, build succeeds |
| `spyuo` | [val-andrushko/SpyUO](https://github.com/val-andrushko/SpyUO/tree/f4223a59f8978376394eb42e837ac900dca0a9bb) (MIT) | .NET 1.x forms with InitializeComponent in the form file, a list view and a library | 0 forms, build fails |
| `taskdialog` | [dotnet/samples](https://github.com/dotnet/samples/tree/0548526c92d9ade7f272bf53fbd9c04fc2618688/windowsforms/TaskDialogDemo/cs) (MIT) | TaskDialog | 0 forms, build fails |
| `formatting` | [dotnet/samples](https://github.com/dotnet/samples/tree/0548526c92d9ade7f272bf53fbd9c04fc2618688/windowsforms/formatting-utility/cs) (MIT) | Formatting utility | 1 form, build succeeds |
| `graphics` | [dotnet/samples](https://github.com/dotnet/samples/tree/0548526c92d9ade7f272bf53fbd9c04fc2618688/windowsforms/graphics/WinFormGraphics) (MIT) | GDI+ drawing | 1 form, build succeeds |
| `framework` | [dotnet/samples](https://github.com/dotnet/samples/tree/0548526c92d9ade7f272bf53fbd9c04fc2618688/windowsforms/helloworld-links/FullFxApp) (MIT) | .NET Framework project with linked sources | 1 form, build succeeds |
| `flexgrid` | [dotnet/samples](https://github.com/dotnet/samples/tree/0548526c92d9ade7f272bf53fbd9c04fc2618688/windowsforms/FlexGridShowcaseDemo/cs) (MIT) | Third-party grid suite | 1 form, build fails |
| `sudoku-vb` | [dotnet/samples](https://github.com/dotnet/samples/tree/0548526c92d9ade7f272bf53fbd9c04fc2618688/windowsforms/Sudoku/VB/sudoku) (MIT) | VB.NET | 1 form, build succeeds |
| `print` | [dotnet/docs-desktop](https://github.com/dotnet/docs-desktop/tree/542aa2c79729faee79374896d9caaf7bd1201f4e/dotnet-desktop-guide/winforms/printing/snippets/overview/csharp) (MIT) | Printing | 1 form, build fails |
| `print-preview` | [dotnet/docs-desktop](https://github.com/dotnet/docs-desktop/tree/542aa2c79729faee79374896d9caaf7bd1201f4e/dotnet-desktop-guide/winforms/printing/snippets/how-to-print-in-windows-forms-using-print-preview/csharp) (MIT) | Print preview | 1 form, build fails |
| `print-form` | [dotnet/docs-desktop](https://github.com/dotnet/docs-desktop/tree/542aa2c79729faee79374896d9caaf7bd1201f4e/dotnet-desktop-guide/winforms/printing/snippets/how-to-print-windows-form/csharp) (MIT) | Printing a form | 1 form, build fails |
| `print-text` | [dotnet/docs-desktop](https://github.com/dotnet/docs-desktop/tree/542aa2c79729faee79374896d9caaf7bd1201f4e/dotnet-desktop-guide/winforms/printing/snippets/how-to-print-text-document/csharp) (MIT) | Printing a text document | 1 form, build fails |
| `invoke` | [dotnet/docs-desktop](https://github.com/dotnet/docs-desktop/tree/542aa2c79729faee79374896d9caaf7bd1201f4e/dotnet-desktop-guide/winforms/controls/snippets/how-to-make-thread-safe-calls/cs) (MIT) | Invoke and BackgroundWorker | 2 forms, build succeeds |
| `async` | [dotnet/docs-desktop](https://github.com/dotnet/docs-desktop/tree/542aa2c79729faee79374896d9caaf7bd1201f4e/dotnet-desktop-guide/winforms/forms/snippets/events/cs) (MIT) | Async event handlers | 0 forms, build succeeds |
| `binding` | [dotnet/docs-desktop](https://github.com/dotnet/docs-desktop/tree/542aa2c79729faee79374896d9caaf7bd1201f4e/dotnet-desktop-guide/winforms/data/snippets/how-to-synchronize-multiple-controls/csharp) (MIT) | BindingSource shared by several controls | 1 form, build fails |
| `binding-grid` | [dotnet/docs-desktop](https://github.com/dotnet/docs-desktop/tree/542aa2c79729faee79374896d9caaf7bd1201f4e/dotnet-desktop-guide/winforms/data/snippets/work-with-data-grid/csharp) (MIT) | Navigating data in a grid | 2 forms, build fails |
| `binding-source` | [dotnet/docs-desktop](https://github.com/dotnet/docs-desktop/tree/542aa2c79729faee79374896d9caaf7bd1201f4e/dotnet-desktop-guide/winforms/data/snippets/design-great-data-sources/csharp) (MIT) | Data source design | 3 forms, build fails |
| `painting` | [dotnet/docs-desktop](https://github.com/dotnet/docs-desktop/tree/542aa2c79729faee79374896d9caaf7bd1201f4e/dotnet-desktop-guide/winforms/controls/snippets/custom-painting-drawing/cs) (MIT) | Custom painting | 2 forms, build succeeds |
| `extend` | [dotnet/docs-desktop](https://github.com/dotnet/docs-desktop/tree/542aa2c79729faee79374896d9caaf7bd1201f4e/dotnet-desktop-guide/winforms/controls-design/snippets/extend-existing/csharp) (MIT) | Extending an existing control | 3 forms, build fails |
| `usercontrol` | [dotnet/docs-desktop](https://github.com/dotnet/docs-desktop/tree/542aa2c79729faee79374896d9caaf7bd1201f4e/dotnet-desktop-guide/winforms/controls-design/snippets/how-to-create-usercontrol/csharp) (MIT) | User control | 2 forms, build fails |
| `usercontrol-guidelines` | [dotnet/docs-desktop](https://github.com/dotnet/docs-desktop/tree/542aa2c79729faee79374896d9caaf7bd1201f4e/dotnet-desktop-guide/winforms/controls-design/snippets/usercontrol-guidelines/csharp) (MIT) | User control guidelines | 2 forms, build succeeds |
| `trackbar` | [dotnet/docs-desktop](https://github.com/dotnet/docs-desktop/tree/542aa2c79729faee79374896d9caaf7bd1201f4e/dotnet-desktop-guide/samples/snippets/csharp/VS_Snippets_Winforms/System.Windows.Forms.FlashTrackBar/CS) (MIT) | Owner-drawn control, legacy project | 0 forms, build fails |
| `vertical-tabs` | [dotnet/docs-desktop](https://github.com/dotnet/docs-desktop/tree/542aa2c79729faee79374896d9caaf7bd1201f4e/dotnet-desktop-guide/samples/snippets/csharp/VS_Snippets_Winforms/TabControl.RightAlignedTabs/CS) (MIT) | Owner-drawn tabs, legacy project | 1 form, build fails |
| `settings` | [dotnet/docs-desktop](https://github.com/dotnet/docs-desktop/tree/542aa2c79729faee79374896d9caaf7bd1201f4e/dotnet-desktop-guide/samples/snippets/csharp/VS_Snippets_Winforms/ApplicationSettings.Create/CS) (MIT) | Application settings, legacy project | 1 form, build fails |
| `potplayer-tray` | [Louis-15/Jellyfin-PotPlayer-Bridge](https://github.com/Louis-15/Jellyfin-PotPlayer-Bridge/tree/371551cabb880bab360700d5d20e55a6cf3d0df9/windows-potplayer-client/PotPlayerBridge) (MIT) | Tray application on a custom `ApplicationContext`, a settings form built in code | 0 forms, build fails |
| `names-vb` | [dotnet/docs-desktop](https://github.com/dotnet/docs-desktop/tree/542aa2c79729faee79374896d9caaf7bd1201f4e/dotnet-desktop-guide/winforms/get-started/snippets/create-app-visual-studio/vb) (MIT) | VB.NET, application framework | 1 form, build succeeds |
| `passbycode-vb` | [DosX-dev/PassByCode](https://github.com/DosX-dev/PassByCode/tree/d8a05246fe198b11bd58f355b81b2de816a9a4b3/source) (MIT) | VB.NET `Declare` and `<DllImport>` methods, application framework, custom controls | 1 form, build fails |
| `rct2launcher-vb` | [Krutonium/OpenRCT2Launcher](https://github.com/Krutonium/OpenRCT2Launcher/tree/67527903a8c3b98320d03cfc3c9a6b4679975684/Launcher) (MIT) | VB.NET, `Exit Try` in nested blocks, localized resources | 8 forms, build fails |
| `cncviewer-vb` | [JasonTitcomb/Basic_CNC_Viewer](https://github.com/JasonTitcomb/Basic_CNC_Viewer/tree/b5df3a689fae0908a8df0bc8fce2ecb9d3411c31/CNCViewer) (MIT) | VB.NET, application framework `UnhandledException` | 13 forms, build fails |
| `basicbrowser-vb` | [Walkman100/BasicBrowser](https://github.com/Walkman100/BasicBrowser/tree/020cf645786f2f6c90bb19d9dc3142332cc140b8) (MIT) | VB.NET, single instance with `StartupNextInstance`, web browser | 1 form, build fails |
| `terraingen-vb` | [CastelliDevHub/swTerrainGenerator](https://github.com/CastelliDevHub/swTerrainGenerator/tree/765a3c2314a68e2dcd05244ae02ad584532ea1ac) (MIT) | VB.NET, `On Error Resume Next` before declarations with values | 1 form, build fails |
| `giftomp4-vb` | [DestroyerDarkNess/GifToMP4](https://github.com/DestroyerDarkNess/GifToMP4/tree/4098e7d795ebdedea30184689e274204d0845658) (MIT) | VB.NET, an XML literal with a CDATA section | 1 form, build fails |
| `viewport-vb` | [Kya-Erebos/Viewport](https://github.com/Kya-Erebos/Viewport/tree/d78a143dc2e90290b1a389973d2584ef5088cb78) (MIT) | VB.NET, `End` with several forms open | 3 forms, build fails |
| `gridpainter-vb` | [Tinkerer-Zlosk/Irregular-Grid-Painter](https://github.com/Tinkerer-Zlosk/Irregular-Grid-Painter/tree/e4c71563d81a842c13a2d8d83eb60cf94bf22b1e/src) (MIT) | VB.NET, the obsolete `Form.Closing` event | 3 forms, build fails |
| `jellyfin-tray` | [jellyfin/jellyfin-server-windows](https://github.com/jellyfin/jellyfin-server-windows/tree/6952a548230f0b9d4f75ee2335419a794817bba6) (MIT) | A tray `ApplicationContext` under `AnalysisMode=AllEnabledByDefault`, `TreatWarningsAsErrors`, a rule set and analyzer packages (#736) | 0 forms, build fails |

[`import-corpus-coverage.md`](import-corpus-coverage.md) lists which mapped WinForms types and members
the corpus forms use, and which mapped rows no corpus form exercises yet. It is generated from the
committed baselines with `docs/winforms-import.md` (`NATIVEFORMS_REGENERATE_DOCS=1` with
`WinFormsMappingTests`).
Most of the types still listed as untested there (list boxes, date pickers, up-down controls, track
bars, masked text boxes, error providers) live in `controls`, which the importer refuses until it can
follow project references outside the selected folder (#585).

#### Original against conversion

On Windows, `python tests/import-corpus/run.py --visual` also checks how the converted WinForms forms look
(#477). After the corpus tests it builds each original project as authored, with the .NET SDK and then
Visual Studio's MSBuild. A .NET Framework project whose reference assemblies the machine lacks is
retargeted to 4.8, the runtime it runs on anyway; the report says so. Two small hosts under
`tests/import-corpus/hosts`, built outside the tree, open the same form twice: the WinForms host (net48
for .NET Framework builds, net10.0-windows for .NET ones) the original type from that build, the
NativeForms host the converted type from the converted build, on the Win32 backend and against the
packages packed from the tree. Each shows the form at the screen's corner, dismisses any message box it
raises, captures the client area through `PrintWindow` with the same code, and writes the bounds of every
visible named control. A form whose conversion does not build is compared through the designer's render
instead, and the report says so.

`ImportVisualTests` then compares each pair. The score is the mean SSIM of the luma over 8×8 windows,
on the client areas aligned at their top-left corner, times the share of the larger area both cover:
1 is identical. Controls are matched by name. One more than a pixel off is named with its offset, such
as `okButton moved +0, +3 px`, as is one that vanished or a client area of another size.
`artifacts/import-corpus/visual.html` shows every form, worst first: the original, the conversion and a
diff picture (red pixels changed, magenta area only one side has). `visual.md` holds the same table and
goes into the job summary.

[`tests/import-corpus/visual.txt`](../tests/import-corpus/visual.txt), next to the pins, holds each
form's score and controls in place. The run fails when a form scores more than 0.005 lower, has fewer
controls in place, or is no longer compared. A form whose original looks different a second after the
capture or when it opens again, because a timer, an animation or random content repaints it, may drop
by 0.25 instead; the report marks it. A form that improves tightens the copy the run writes to
`artifacts/import-corpus/visual.txt`; commit that file, or run with `--regenerate-visual` to write it in
place. A form whose original does not build or open scores 0. The `visual` job of
`import-corpus-wide.yml` runs the core set weekly and any set on demand
(`gh workflow run import-corpus-wide.yml -f visual-set=wide`). The scores are summarised in
[`import-corpus-coverage.md`](import-corpus-coverage.md#original-against-conversion).

### Converting WinForms C#

`ProjectImporter` converts WinForms sources during staging. For in-memory use, pass a dictionary
of relative paths and C# text to `WinFormsConverter.Convert`. Its result contains the rewritten
files, paths of forms and user controls, and a migration report. It reads syntax and metadata
without running the input project. The installed Windows Desktop reference pack or a cached
`Microsoft.WindowsDesktop.App.Ref` gives Roslyn the original types on any host. If neither is
available, the report flags the reduced accuracy of name-based mapping.

The converter registers all three backends, translates designer fields, events, component cleanup,
fonts, enums, invocations and `DataBindings.Add`/`new Binding` (a typed `Bind` on a known observable
source, compiled members where the item type is known — passed as `memberPath:`/`propertyMember:` arguments where
the returned binding is used as a value — `[Bindable]` on the project's classes otherwise). A class deriving from
`BindableComponent` or `BaseCollection` derives from the compatibility package's class of that name. It converts
table coordinates, grid columns, unbound rows and data tables. Check custom column selectors,
virtual grids and third-party themes in the report. The initial compiler check runs the
toolkit's source generators the converted build runs, over the project's `AdditionalFiles`: a form's
`…Assets` class and a `Strings.resx` accessor resolve there as in the build. It can still flag
references supplied by sibling projects or restored packages. Build the converted solution to verify
those references. Unsupported WinForms-only operations and
extension classes stay under `#if WINFORMS_ORIGINAL` with their location in the report, whether the member is
named through a receiver (`this.RecreateHandle()`) or bare (`RecreateHandle()`) in a class deriving from a toolkit
type; a bare name that may be a type or a namespace (`NoteStore.Add(…)`) is left for the build to resolve.

#### Controls .NET removed

.NET Framework 1.x forms often use controls that .NET Core 3.1 removed. The importer converts them before
the mapping (`WinFormsLegacy`, #468). It recognises them by name and namespace in the designer file and the
code-behind, so the reference pack is not needed. Each change is in the report with file and line.

- **`MainMenu`, `ContextMenu`, `MenuItem`** become `MenuStrip`, `ContextMenuStrip` and `ToolStripMenuItem`.
  `Form.Menu` docks the strip at the top. In `InitializeComponent` the form grows by its height (24 pixels) and
  the form's other controls move down. `Shortcut` values become `Keys` chords (`CtrlO` becomes
  `Control | O`). An item with the text `-` becomes a `ToolStripSeparator`. `RadioCheck` items between the same
  separators share a `CheckedGroup`, so checking one unchecks the others. `Popup` becomes `DropDownOpening` or
  `Opening`, and `Control.ContextMenu` becomes `ContextMenuStrip`. The constructors (`new MenuItem(text, onClick,
  shortcut)`, `new MenuItem(text, items)`, `new ContextMenu(items)`) and `MenuItems.Add(text)` convert too; the
  eight-argument one with merge settings, handlers and items becomes `MenuCompat.SetUp` on a new item, also as the
  `base(…)` call of a deriving class (#1020).
  A deriving class's `base(text, onClick[, shortcut])` and `base(text, items)` calls get the image argument the
  `ToolStripMenuItem` constructors take (#1054).
  `MdiList` makes the item the strip's `MdiWindowListItem`, `MergeType` and `MergeOrder` become `MergeAction`
  and `MergeIndex` (`MenuMerge` values to `MergeAction` ones), `GetForm` becomes `FindForm`, and `Parent` reads
  the owner item or strip. `MenuItems[i]` reads the `ToolStripMenuItem` it holds, a `foreach` over `MenuItems`
  skips the separators, and a variable typed `Menu` becomes `object`, as the three successors share no base.
  Overrides in a class deriving from a removed menu move to the successor's hooks: `OnPopup` to
  `OnDropDownOpening` or `OnOpening`, `OnCollapse` to `OnClosed` or `OnMenuDeactivate` (#762). The
  compatibility package (`Hawkynt.NativeForms.WinForms`) serves the rest under their own names: `IsParent`,
  `Mnemonic`, `DefaultItem` (the bold menu font), `MdiList` and `MdiListItem`, `GetMainMenu`, `GetContextMenu`,
  `CloneMenu`, `MergeMenu` and `FindMergePosition` with the .NET Framework's merge rules, and a context menu's
  `Name`. Owner draw (`OwnerDraw`, `DrawItem`, `MeasureItem` and their overrides), `BarBreak`, `Break` and a context
  menu's `RightToLeft` keep their names; `Select`, `PerformSelect` and an `OnSelect` override become `Highlighted`,
  `PerformHighlight` and `OnHighlighted` (#762). On a menu bar, which has one row, `BarBreak` and `Break` change
  nothing.
- **`ToolBar` and `ToolBarButton`** become a `ToolStrip` docked at the top. Each button style gets its own
  item: `PushButton` a `ToolStripButton`, `ToggleButton` one with `CheckOnClick`, and `Separator` a
  `ToolStripSeparator`. `DropDownButton` becomes a `ToolStripSplitButton` with `DropDownArrows`, or a
  `ToolStripDropDownButton` without. `Pushed` becomes `Checked` and `PartialPush` the mixed check state. The
  bar's `ImageList` goes to each button. Without `ShowToolTips` the tool tips are left out, as WinForms showed
  none. `ButtonClick` is split when the handler only tells the buttons apart, as an `if (e.Button == b)` chain
  or a `switch` on `Buttons.IndexOf(e.Button)` or on the button's `Text` or `Tag`. Each branch then becomes the
  `Click` handler of its button. Otherwise each button gets an adapter, which calls the original handler
  with the button as `e.ClickedItem`. Without `TextAlign = Right` a button with an image and text shows the text under the image
  (`TextImageRelation = ImageAboveText`), and `ButtonSize` gives every button but the separators that size.
  `Buttons` becomes the strip's `Items`, `ImageSize` its `ImageScalingSize`, a button's `Rectangle` its `Bounds`
  and `Parent` the strip; `ToolBarButtonClickEventArgs` are the item-clicked arguments, and an `OnButtonClick`
  override becomes one of `OnItemClicked`. In code `Style` reads the item's kind back and switches a button
  between `PushButton` and `ToggleButton`; `Appearance`, `TextAlign` and `ButtonSize` come from the
  compatibility package, with the `ToolBarAppearance`, `ToolBarTextAlign` and `ToolBarButtonStyle` enums (#762).
  The bar's `BorderStyle` stays, and an `OnButtonDropDown` override becomes one of `OnItemDropDownOpening`.
- **`StatusBar` and `StatusBarPanel`** become a `StatusStrip` docked at the bottom with
  `ToolStripStatusLabel`s. `AutoSize = Spring` sets `Spring`. The default sunken border and `Raised` become a
  border on all sides. With `ShowPanels = false` (the default) the bar's `Text`, in the designer and in code,
  goes to a spring label of its own (`statusBar1Text`). `PanelClick` reaches the handler with the panel as
  `e.ClickedItem`. A panel that neither springs nor fits its contents keeps a fixed width: its `Width` (100
  unless set) raised to its `MinWidth`. `Alignment` becomes `TextAlign`, `Panels` the strip's `Items`, and
  `Parent` the strip. In code, `AutoSize` and `BorderStyle` translate to `Spring`, `AutoSize`, `BorderSides`
  and `BorderStyle`, reading back as the compatibility package's `StatusBarPanelAutoSize` and
  `StatusBarPanelBorderStyle`; `new StatusBarPanel()` is a 100-pixel label with a sunken border, `BeginInit`
  and `EndInit` go, and `new StatusBarPanelClickEventArgs(panel, …)` keeps the panel. An `OnPanelClick`
  override becomes one of `OnItemClicked`, and `MinWidth` in code comes from the compatibility package (#762).
  A panel's `Style` translates to `OwnerDraw`, reading back as the package's `StatusBarPanelStyle`, and the bar's
  `DrawItem` and an `OnDrawItem` override stay, with `StatusBarDrawItemEventArgs` as `StatusStripDrawItemEventArgs`.
  `ShowPanels` in code comes from the compatibility package: a bar the code creates, held in a local or a field,
  shows its `Text` and hides its panels until it is set; for a bar of `InitializeComponent` the label and the
  panels take turns (#1020).
  A class deriving from `StatusBar` starts the same way: `ShowPanels = false` is the first statement of its
  constructors (#1054).
- **Object initializers and deriving classes** (#1054): members set in `new MenuItem { … }`, `new StatusBarPanel { … }`,
  `new ToolBar { … }` and the like translate in place, one that becomes several members as several, and items listed
  in `MenuItems`, `Buttons` or `Panels` become the successor's items, a text too. An item with the text `-` or the style
  `Separator` becomes a `ToolStripSeparator`, and a button with the style `DropDownButton` a `ToolStripDropDownButton`.
  A member the successor has nothing for is left out and reported. A class that derives from a removed menu, tool bar or
  status bar, itself or through a class of the project, has the members it inherits translated with and without `this.`,
  unless it declares one of that name. A target-typed `new() { … }` converts as `new MenuItem { … }` does wherever the
  project's declarations tell its type: an assignment, an argument, an element of an array, a list or a dictionary, a result
  (#1124), and in a lambda the delegate's (#1135): one the project declares, `Func`, `Action`, `Predicate`, an event's handler, or what
  a list, a `ConcurrentDictionary` or a `Lazy` calls. As an argument of another method the project does not declare, the report
  asks for the type.
- **`PanelClick` in code** (#1124): `bar.PanelClick += …` becomes `ItemClicked`, with `e.StatusBarPanel` as `e.ClickedItem`. The strip
  raises it for a click of the left button. In a project that reads `e.Button`, `e.Clicks` or the position, handlers keep
  `StatusBarPanelClickEventArgs` and are attached through the compatibility package, `StatusBarCompat.AddPanelClick(bar, handler)`,
  which calls them for every button (#1135).
- **`DataGrid`** becomes a `DataGridView`. The table style named by `DataMember` (or the first one) is
  folded into the grid, and its column styles become text and check columns. Each column reads its
  `MappingName` from each `DataRow` or `DataRowView`, with `NullText`, `Format` and `TrueValue`/`FalseValue`.
  `AllowSorting` sets the columns' `SortMode`. Without its own `Width`, a column gets the 75-pixel
  `PreferredColumnWidth`. `DataSource` with `DataMember` binds the table of that name, and so does
  `SetDataBinding`. `CurrentCell` becomes the selected row and the current column. The caption is a `Label`
  above the grid (`dataGrid1Caption`), and `CaptionText` and `CaptionVisibleChanged` reach it from code too.
  The grid's and the table style's colours go to `BackgroundColor`, `GridColor` and the default, column
  header and row header cell styles. Code that reaches the folded table style, also through
  `TableStyles[i]`, reaches the grid, and its `GridColumnStyles` are the grid's `Columns`. `grid[row, column]`
  is the cell's `Value` at `[column, row]`; `VisibleRowCount`, `VisibleColumnCount`, `FirstVisibleColumn`
  and `Scroll` carry over. A class deriving from `DataGrid` calls `CancelEdit` and `ClearSelection` for
  `CancelEditing` and `ResetSelection`, and subscribes `RowHeaderClick` as `RowHeaderMouseClick`. The
  compatibility package (`DataGridCompat`) serves `DataGridCell`, `GridLineStyle`, `HitTest(Point)`,
  `GetCellBounds(cell)`, `GetCurrentCellBounds`, `BeginEdit`/`EndEdit` with a column style,
  `IsSelected`/`UnSelect` and `IsExpanded`. A column's `WidthChanged`, `ReadOnlyChanged`, `AlignmentChanged` and
  `HeaderTextChanged` run from the grid's `ColumnWidthChanged`, `ColumnStateChanged`, `ColumnAlignmentChanged` and
  `ColumnHeaderTextChanged` for that column, and `GridColumnStyles.CollectionChanged` is that of the grid's `Columns`. The settings of
  links and parent rows are dropped: `DataGridView` shows one table, and code that navigates keeps its grid.
  Code that works on a `DataGrid` directly, as a class deriving from it does, has its members converted the same way (#1124):
  `this[row, column]`, `CurrentRowIndex`, `Select(row)`, the colours, and overrides of `OnRowHeaderClick` and `OnScroll`. A
  `DataGridTableStyle` a method creates in a local variable and adds to the grid is the grid itself, and a column's
  `MappingName` comes from the compatibility package.
- **A `DataGrid` the project keeps** (#1135): code that uses what only the original has makes the project keep its grids, table styles and
  column styles, as the compatibility package's classes of these names. That is code that sets the caption, `AllowSorting` or
  `PreferredColumnWidth`, reads `ListManager` or the scroll bars, overrides an editing hook, adds table styles for several tables, binds a
  relation (`Customers.Orders`), navigates to related rows (`Expand`, `NavigateTo`, `Navigate` and the like), relates its tables or
  reads the schema of a `DataSet` (`ReadXmlSchema`, `ReadXml`) while a grid allows navigation (#1136), shows a `DataSet` without a `DataMember` (#1153) or derives a class from a column style. The report names what it was. The package's `DataGrid` is a
  `DataGridView`: it draws the caption inside its bounds, applies the table style of the table it shows, and lets a class deriving from a
  column style paint, read, edit and commit its cells in `Paint`, `GetColumnValueAtRow`, `Edit` and `Commit`. Its rows and its
  current row are those of the `BindingContext`'s `CurrencyManager`. A row
  with related rows expands to show a link per relation; a link leads to the related rows, with the row left as a parent row under the
  caption and the caption's button leading back. A `DataSet` without a `DataMember` is one row whose links are its tables. A screen reader
  reaches the links, the parent rows and the caption's buttons.
Code-behind that calls the WinForms runtime API converts unguarded: `Application` (`DoEvents`,
`StartupPath`, `ProductName`, `OpenForms`, `ThreadException`, `Idle`, `ApplicationExit`), `MessageBox.Show`
with every overload including default button and options, `Invoke`/`BeginInvoke`/`EndInvoke`, the
`Control` geometry, z-order and focus methods, `Controls.Find`, `Form.ShowDialog(owner)`, `Activate`,
`Hide` and `using` a dialog, `FormClosedEventArgs.CloseReason`, `Clipboard` with images and data objects,
`Cursor.Current`, `Screen`, `SystemInformation`, `SendKeys`, `Keys`, `ModifierKeys`, `MouseButtons` and
`MousePosition`, `InvokeAsync`, `Right`/`Bottom`, `DefaultFont`, `FromHandle`, `Application.MessageLoop` and
`RenderWithVisualStyles`, and `SystemInformation.MenuFont`. `Invoke`/`BeginInvoke(d, new object[] { a })` (or with
the arguments listed) of a void delegate with one to three parameters becomes the toolkit's generic overload,
`BeginInvoke(d.Invoke, a)`, each argument cast to its parameter's type (#578). `Application.UseWaitCursor` comes from the compatibility package; `KeyEventArgs.Modifiers`
and `KeyValue` are rewritten into `KeyData` and `KeyCode`. Toolkit events are `EventHandler<TArgs>`, so a
WinForms `XEventHandler` delegate type (`ScrollEventHandler`, `KeyEventHandler`, ...) and
`System.ComponentModel.CancelEventHandler` become `EventHandler<XEventArgs>` wherever code-behind names them:
fields, parameters, locals and event declarations. `+= new ScrollEventHandler(m)` and `-=` subscribe the method
group `m`, and `Invoke`/`BeginInvoke(new D(m))` with a project delegate `D` that takes nothing passes `m` to the
`Action` overload (#625). The `Url` of the `WebBrowser` navigation arguments
becomes a `Uri` made of the toolkit's address string. `SetStyle` and `UpdateStyles` are dropped, and `GetStyle` of
`UserPaint`, `ResizeRedraw`, `AllPaintingInWmPaint`, `DoubleBuffer` or `OptimizedDoubleBuffer` is `true`, because
the toolkit's canvas always works that way; `GetStyle` of any other style is reported (#578). A read of a
property the import drops (`if (grid.ImeMode == ImeMode.Off)`) becomes the one value it has here
(`ImeMode.NoControl`, `UseVisualStyleBackColor` `true`); without such a value the report names the member and why it
is dropped, and the statement stays under `#if WINFORMS_ORIGINAL` (#716). A list item's `SubItems`
become its `Cells` (the label's cell first, as WinForms counts them), and `new ListViewItem(text, imageKey)` the
label with `ImageKey` set, since the toolkit's two-string constructor takes a column text (#765).
Every toolkit control is `IDisposable` with an overridable `Dispose(bool)`, so a custom
control's `Dispose(bool)` override and its `IsDisposed`, `Disposing` and `Disposed` uses stay as written (#578).
`Application.AddMessageFilter`/`RemoveMessageFilter` and an `IMessageFilter` with its
`PreFilterMessage(ref Message)` stay as written; GTK and Cocoa offer them the input messages they synthesize (#578).
`tests/import-corpus/runtime` holds a sample
that uses all of them, and `WinFormsRuntimeApi.baseline` counts, by symbol, what its conversion still
guards or breaks; the count may only fall.
GDI+ painting in code-behind is converted onto the `Hawkynt.NativeForms.WinForms` package. Paint,
`DrawItem` and other handlers keep their `Graphics`, `Pen`, `Brush`, `StringFormat`, `GraphicsPath`,
`Matrix`, `TextRenderer` and `ControlPaint` calls. Each `e.Graphics` becomes one wrapper around the toolkit's
`IGraphics` for the whole handler, so transforms and clips behave as in WinForms. A control's `CreateGraphics()`
becomes the same wrapper around the toolkit's `ControlGraphics`, which it disposes with itself; it measures on
every backend and draws as [backends.md](backends.md#drawing-outside-a-paint) describes (#578). `SystemColors`,
`SystemBrushes` and `SystemPens` follow the NativeForms theme in that code. A method that uses something
without a counterpart, such as a `HatchBrush` or `Graphics.FromHdc`, stays under `#if WINFORMS_ORIGINAL`.
The report entry names what it uses. A converted method that fails on a toolkit member it calls is kept
whole the same way. The converted project references the package only when converted drawing is compiled.
[`winforms-import.md`](winforms-import.md#gdi-drawing) lists every GDI+ type and member by area.

The importer wires clickable labels to the painted widget for the pinned package versions.
It also lists platform compatibility warnings (CA1416) even after a successful build. Review
uses of Windows APIs such as registry-backed settings before running the app elsewhere.

The converted project keeps the project's analysis settings (`AnalysisMode`, `AnalysisLevel`,
`TreatWarningsAsErrors`, `WarningsAsErrors`, `CodeAnalysisRuleSet`, analyzer packages); the report lists
each as carried over. The importer's own check build runs with the default analysis and without warnings
as errors, so such a configuration neither fails it nor keeps it busy for minutes, and your own build still
applies it. A check build given a time limit (the import corpus allows 10 minutes,
`NATIVEFORMS_CORPUS_BUILD_TIMEOUT` in seconds) is stopped and reported as `Build timeout` when it runs over.

### Older and other designers' code

The importer reads `InitializeComponent` in every shape a designer wrote it, not only the modern
Visual Studio one, and brings it into the shape the designer opens (`LegacyDesignerCode`, #476).
`DesignerShapes.cs` in the design tests holds one form per shape. `DesignerShapes.baseline` records
what each one still leaves for review. A test fails when a shape converts worse.

| Written as | Converted to |
|---|---|
| A .NET 1.x single-file form: `InitializeComponent` in `Form1.cs`, inside `#region Windows Form Designer generated code`, no partial class | `Form1.cs` and a partial `Form1.Designer.cs`, see below |
| `System.Windows.Forms.` qualified names, or `using` and simple names; `this.` or none (.NET 8) | Either way, as written; bare `SuspendLayout()`, `ResumeLayout(false)` and `PerformLayout()` are layout calls |
| `((System.ComponentModel.ISupportInitialize)(x)).BeginInit()` / `EndInit()` | Dropped with a report entry; toolkit controls need no bracket. Also for the project's own controls derived from one, unless they implement the interface themselves |
| `Controls.AddRange(new Control[] { ... })`, `Items.AddRange(new object[] { ... })` | Kept; the surface shows the children and items |
| `new System.EventHandler(this.x_Click)` or a method group | The method group |
| `new System.Decimal(new int[] { 50, 0, 0, 0 })` (CodeDom's decimal) | `50M` |
| `AutoScaleBaseSize = new Size(5, 13)` (.NET 1.x) | `AutoScaleDimensions = new SizeF(6F, 13F)` and `AutoScaleMode.Font` |
| `AutoScale = false` | `AutoScaleMode.None` |
| `new ResourceManager(typeof(Form1))` (before 2005) and `ComponentResourceManager` | Both read with `GetObject`/`GetString`, see *Imported resources* |
| `Dispose(bool)` testing `components != null` inside `if (disposing)` (VS 2003, SharpDevelop) | The designer's own `Dispose`, as for the modern pattern |
| A loop, a helper call or other code a designer does not write | Moved to `OnComponentsInitialized()` in the code-behind |

**Single-file forms are split.** The designer reads and writes only a `.Designer.cs`. A form whose
`InitializeComponent` lives in its own file therefore becomes two files. The component fields,
`components`, the designer's `Dispose(bool)` and `InitializeComponent` with its `#region` move as
written into a new partial `Form1.Designer.cs`. It gets the file's using directives and namespace.
`Form1.cs` keeps everything else: the constructor, `Main`, the event handlers, attributes and
comments. Its class becomes `partial`. A project with an explicit item list gets
`<Compile Include="Form1.Designer.cs">` nested under `Form1.cs`. The form's `.resx` nests under the
pair as in a Visual Studio 2005 project. The report names the moved members on the class's line. A
nested form class, or one under `#if`, stays as it is and is reported instead. A form is known by its
base type: a class that derives from `Form` or `UserControl` is split even when it has no component
fields, such as an empty dialog. A class with a method called `InitializeComponent` but no base type,
or another base and no designer fields, is no form and stays untouched.

**Hand-written statements move out.** A statement in `InitializeComponent` that touches no
component, such as a loop that creates buttons or a call to a helper, moves to
`partial void OnComponentsInitialized()` in the code-behind before the conversion. This is the move
a save makes (*Moving code out of the designer file on save*). The statement now runs after the
designed initialization. Each move is reported with the line it came from. A statement that cannot
move, a `return` or one that shares a local with code that stays, remains in the designer file. The
designer shows it read-only, and the report lists it as needing attention with its line. Nothing is
dropped.

**Scaling.** .NET 1.x scaled by `AutoScaleBaseSize`, a pangram measured with GDI+ and divided by
44.55. `AutoScaleDimensions` is the alphabet's average character width, which reads about a fifth
wider for the same font. The importer scales the width by 6/5, so MS Sans Serif 8.25's `5 × 13`
becomes `6 × 13`, the value Visual Studio 2005 writes for that font. For other fonts the result is
close but not exact. Check forms with other fonts on the surface. In code-behind,
`AutoScaleBaseSize` and `AutoScale` translate through the mapping table to the same toolkit members.

**Implicit usings.** A .NET 6+ project usually turns on `<ImplicitUsings>`. The importer then checks
the converted code with the SDK's implicit usings, as the real build does.
`WinFormsConverter.Convert(..., implicitUsings: true)` does the same in memory.
The controls .NET removed are found the same way: a simple `DataGrid` or `MenuItem` is the WinForms one where the file's own `using`,
a `global using` of another file, a `Using` item or the implicit usings of a WinForms project import the namespace. `Using` items for
`System.Windows.Forms` and `System.Drawing` leave the project file, as each converted file imports what it uses.

**Conditional code.** Code under `#if` is converted and checked with the constants of its project: every `DefineConstants` of the
project file and the SDK's for .NET 10 (`NET`, `NET8_0_OR_GREATER`, …). A referenced project keeps its own constants. `DEBUG` counts as
not set, as in the Release build. A branch these constants switch off (`#if DEBUG`, the other side of an `#else`) is converted
in a second pass with the fewest constants changed that switch it on, and put into the converted file; report entries about it
start with `With DEBUG:` (#1145). Where the branch needs a line outside it, that line goes under the same condition. Six further
combinations of constants are converted per project; past that, and where a pass does not line up with the file, the report says
which code keeps its Windows Forms names. A branch no build of the converted project reaches stays as it is, `#if NETFRAMEWORK` for example.

### Custom controls, user controls and inherited forms

A project's own controls keep their class and derive from the toolkit counterpart of their WinForms
base (#472): `class RoundButton : Button` stays a toolkit `Button`, and a class deriving from
`Control` itself becomes an `OwnerDrawnControl`, which paints through `OnPaint` and `IGraphics`.
`ScrollableControl` becomes `Panel`, and `ContainerControl` and `UserControl` the toolkit's
`UserControl`, whose `Load` runs once when it first gets its handle, as in WinForms, and which keeps an
`ActiveControl` and asks `ProcessTabKey` for Tab, as a `ContainerControl` does.

Each override of a WinForms member is translated in one of three ways:

| WinForms override | Converted |
|---|---|
| The toolkit has the same overridable member (`OnClick`, `OnPaint`, `OnTextChanged`, `OnKeyPress`, `OnResize`, `OnHandleCreated`, `DefaultSize`, …) | Kept as an override. |
| The toolkit raises an event of the name instead (`OnMouseEnter`, `OnLayout`, …) | The method becomes `virtual`, its `base.` call is removed, and each constructor first relays the event to it: `this.MouseEnter += (_, e) => this.OnMouseEnter(e);`. A class without a constructor gets one. |
| Native-only (`CreateParams`, `CreateHandle`, `ProcessCmdKey`, `ProcessDialogKey`, `OnPaintBackground`, …) | Kept under `#if WINFORMS_ORIGINAL` and reported with the reason. |
| `WndProc` of a form or a native control (`Form`, `TextBox`, `Button`, …) | Kept as an override, with its `DefWndProc` calls. One that tests `m.Msg` against a message outside the key, character, button, move and vertical wheel messages, or other than against a constant, is reported too: that message arrives on Win32 only. |
| `WndProc` of a control that becomes owner-drawn (`Control`, `UserControl`, a `Panel` …) | Kept as an override when every test of `m.Msg` compares it with one of the messages an owner-drawn control receives (the key, character, button, move and vertical wheel messages; `==`, `!=`, `switch` cases and constant patterns, also through an enum cast). Another message or a range or computed test keeps it under `#if WINFORMS_ORIGINAL`, reported with the message it lacks. `DefWndProc` is kept. |

`SetStyle`, `UpdateStyles`, `DoubleBuffered` and `ResizeRedraw` are dropped: an owner-drawn control
always paints itself double-buffered and repaints when resized. `new Font(font, style)` becomes
`font.WithStyle(style)`. A GDI+ `OnPaint` body stays under `#if WINFORMS_ORIGINAL` and is reported.

A class derived from a type that is sealed, a struct or without a usable constructor in NativeForms, a `DataGridViewRow` for
example, stays under `#if WINFORMS_ORIGINAL` with all its parts (#1175). Its report entry names the class, that type and what to do
instead; a use of the class elsewhere is reported with a reference to that entry. What an application creates itself can be derived
from: items, nodes, styles, components, dialogs, paper and printer settings, and event data. An override of `Clone` returns the
toolkit's type there, and its `return` values are cast. An item or node class with state of its own
gets a `CreateCloneInstance` that runs its parameterless constructor for a copy, as Windows Forms does. A class without a public one gets
none: `Clone` throws in Windows Forms, here it copies the fields. `SubItems` inside a class derived from `ListViewItem` becomes `Cells`.

Code that names the type of a control's collection gets the toolkit's (#1182): `ListView.ListViewItemCollection`,
`ListView.ColumnHeaderCollection` and `ListViewGroupCollection` become an `ObservableList<T>` of items, columns and groups, the
`ObjectCollection` of the lists an `ObservableList<object>`, and the layout panel's style collections a `TableLayoutStyleCollection<T>`.
The items of a `ListViewGroup` are a read-only view of the list's, of another type: passing them as `ListViewItemCollection`
gives a report entry `ListViewGroup.Items` that says what to write instead (`IReadOnlyList<ListViewItem>` fits both).
`Add` returns nothing in the toolkit: code that uses the position (or the `ListViewItem`) it returns in Windows Forms gets an
entry that names `Add` and where to read the value instead.

Designer attributes become the toolkit's, without reflection:

| WinForms attribute | Converted |
|---|---|
| `[Category]` | `[DesignerCategory]` |
| `[Browsable]`, `[ToolboxItem(false)]`, `[DesignerSerializationVisibility(Hidden)]` | `[DesignerBrowsable]` (`false` for the last two) |
| `[DefaultValue(value)]` | `[DesignerDefault(value)]`; the `(type, text)` form is dropped |
| `[DefaultEvent]` | `[DesignerDefaultEvent]`, the event a double-click on the control creates a handler for |
| `[Description]` | the member's `<summary>`, unless it already has one |
| `[DefaultProperty]`, `[ToolboxItem]`, `[ToolboxBitmap]`, other `[DesignerSerializationVisibility]` | dropped |
| `[Designer]`, `[Editor]` | dropped and reported: the designer has no custom designers or editors |
| `[TypeConverter]`, `[Localizable(true)]` | kept and reported |

A class derived from `UITypeEditor` stays under `#if WINFORMS_ORIGINAL`: WinForms' property grid finds it by
reflection. Give the property's row `PropertyGridEditor.Custom` and call the editor's form from `EditValue`.

**Code around controls.** What suites hand around in hand-written code is converted by what flows where in the
whole project:

| WinForms code | Converted |
|---|---|
| A parameter, field, local or collection of `ToolStrip` that also takes a menu, a drop-down or a status bar | `IToolStrip`, or `ToolStripBase` when only bars go in; also a public method's parameter whose code allows it, as another project can call it |
| `x is ToolStrip` | `x is IToolStrip`, or `ToolStripBase` for a control |
| `IContainer`, `Container` and `Component` in code that puts toolkit components in a container | the toolkit's, as in designer files; a component without a window keeps its `Dispose` |
| A `Font` that is `null` | `default`: a NativeForms font is a value, and the empty one equals no font that was made |
| `using (var f = new Font(…))` | a plain local: a font holds nothing to dispose |
| `control.Parent` set to or read as a drop-down | the package's `DropDownParent`, as a NativeForms drop-down is a component; it also answers for a hosted control nobody set it on |
| `e.Data` of a drag event | the package's `e.DataObject` |
| A `ToolStripControlHost` added to a drop-down | kept: the drop-down shows the control |
| `using (var g = …)` around `g.GetHdc()` in a constructor | kept aside under `#if WINFORMS_ORIGINAL` and reported: there is no Win32 device context |

Opened in the designer, the converted classes are in the toolbox with their categories, descriptions
and defaults; a user control shows its own design on every form that hosts it.

**Inherited forms.** A form or user control may derive from another designed class of the project
(`class EditForm : BaseForm`). The derived `.Designer.cs` only touches the base's `protected`,
`internal` or `public` controls; the importer converts those statements against the base's fields
and does not recreate them. In the designer, the derived form opens with the base's controls laid
out first (`DesignInheritance.FindBase`, any depth), as in Visual Studio:

- A reachable inherited control can be moved, resized and edited; the change is written to the
  derived `.Designer.cs`, never to the base.
- A `private` one is locked: it shows, but its properties and events cannot be changed, it cannot be
  moved, and nothing can be dropped into it.
- No inherited control can be deleted, renamed or reparented; the command names the base to change instead.

The base layout comes from the base's own `.Designer.cs`; edit the base form to change it.

### Imported resources

The importer reads the form's neutral values from `resources.ApplyResources` and `GetString`
into `InitializeComponent`. Translations remain in their culture files. A localizable form calls
`ApplyCultureResources()` and the toolkit's source generator emits the assignments.
Application resources such as `Properties/Resources.resx` get typed accessors from the same
package. The original Visual Studio accessor stays on disk, excluded from compilation.

The converted project embeds no `.resources` manifest resources: the `.resx` files feed the
generator instead of MSBuild's resource compiler, which would load Windows-only types and cannot read
old serialized objects on .NET 10. Code that builds its own manager by manifest name,
`new ResourceManager("Formatter.Resources", GetType().Assembly)` or `new ResourceManager(typeof(Resources))`,
therefore reads the generated class's `ResourceManager` instead (`global::Formatter.Resources.ResourceManager`),
so `rm.GetString("WindowCaption")` and the rest of the code stay as written. The report lists each such
line. A name that matches no converted `.resx` (a form's own file, a resource embedded by other means)
stays as written and is listed as needing attention.

A form's images move to an editable sibling file such as `HomeAssets.resx`. Embedded and linked
bitmaps become PNG bytes with transparency. Icons and cursors keep their ICO and CUR data; a form's
`Cursor` becomes `Cursor.FromBytes`. A metafile saved as PNG converts; a vector EMF or WMF is
reported. Each supported `ImageList` stream becomes individual PNG entries, with the keys of
`Images.SetKeyName` passed to `AddPng`. Colour strips of 4, 8, 16, 24 and 32 bits and the 1-bit mask
decode pixel for pixel; the report names the strip's depth, and `ColorDepth` stays at 32 bits so the
images are not reduced a second time. In code-behind, `a.ImageStream = b.ImageStream` becomes
`a.Clear(); a.AddRange(b);` and `Images.SetKeyName` becomes `SetKeyName`.

Other binary-serialized values become code where `InitializeComponent` reads them, also inside an
`AddRange` array or a local's initializer: a `TreeNode` with its children, name, icons, check state,
colours and font; a `ListViewItem` with its sub-items, icon and check state; a string array such as
`TextBox.Lines`; and the value types of older designers (`Point`, `Size`, `Rectangle`, `Color`,
`Font`, `Padding`). What the toolkit has no member for (an item's own colours, font and group, a `Tag`
object) is listed in the report. Typed values in converter text
keep their form, and a font size in px, in, mm or doc becomes points (pixels at 96 DPI).

The importer reads the records with `System.Formats.Nrbf`, never executes serialized classes, and
handles the downlevel 0x101 image-list format with an optional mask. A serialized value in a
culture file, in application resources or of an unknown type stays in the resource file, and the
report names its type and size. Linked text files (with their encoding), byte arrays and streams
are embedded, so the accessor generator sees them. The importer only follows links inside the
imported tree. Unsupported or damaged data stays in the source resource file and appears in the
report. An existing asset file prevents publication of the staged output.

### Imported settings

The importer reads the active defaults from `Settings.settings` and `app.config`. Configuration
values override declared defaults. It keeps an original `Settings.Designer.cs` alongside the new
`Settings.NativeForms.cs` and removes the old file from compilation. Calls such as
`Properties.Settings.Default.LastPath`, `Save()`, `Reload()` and `Reset()` keep their names.

The generated class persists user values as invariant strings in a JSON file in the user's
application data folder, under the settings namespace. Application values are read-only.
Missing or corrupt files use the project defaults. Existing user profiles are left in place.
Review custom types, providers and configuration keys that cannot be used as property names in
the migration report. Code that accesses the Windows registry directly remains platform-specific.
Colours are saved as WinForms writes them: a known colour's name, else `A, R, G, B`.

A hand-written settings class, one deriving from `ApplicationSettingsBase` with `[UserScopedSetting]`,
`[ApplicationScopedSetting]` and `[DefaultSettingValue]` properties, keeps its members. It loses the base
class and the settings attributes and becomes `partial`; a generated `<file>.NativeForms.cs` holds the values its
`this["Name"]` accessors read and write, loads them on first use, and adds `Save()`, `Reload()`, `Reset()` and
`Upgrade()`, persisted like the generated class (#578). A class that uses more of the base class, such as
`Synchronized`, `SettingsKey`, `PropertyChanged` or an override, stays as written and is reported with the
members it uses.

### Opening nested forms

The design surface replays `TabPages`, both panels of a `SplitContainer`, table cell coordinates,
row and column sizing and spans. Strip buttons, menu trees and grid columns appear in their
owning control. Combo and list boxes show literal items. The preview ignores expressions such as
factory calls, custom value selectors and event handlers. They stay in the document for runtime.
Deleting a component removes its collection entry, including an entry in an `AddRange` array.

### The WinForms mapping table

Every step of the WinForms importer (epic #178) reads one table, `WinFormsMapping.Default`
(`NativeForms.Design/Import`, #235): data, not code, so coverage is measurable and a new mapping is one line.

- **Types** map to a NativeForms type, or to none, with the fallback the importer applies (owner decision on
  #177): a placeholder panel that names the original type for a control, `#if WINFORMS_ORIGINAL` for other
  code, a shim only where its behaviour is clear.
- **Properties, events and methods** end in one tier (`WinFormsMemberMap.Tier`), in this order of preference:
  - *native*: `Same`, `Rename`, or `Convert` (an enum through its member map, a font, an image, a cursor, a URI,
    or an event whose handler takes other arguments);
  - *translate*: `Translate` with a `WinFormsTranslation` rule that rewrites the member into toolkit code;
  - *compat*: `Compat`, served under its WinForms name by the `Hawkynt.NativeForms.WinForms` package;
  - *drop*: `Drop` with the reason nothing visible is lost.

  `Unsupported` with a fallback is the temporary state the tiers replace. A member a type does not list is
  looked up on its base type's entry (`FindProperty("Button", "FlatStyle")` finds `ButtonBase`'s);
  `InheritsMembers = false` stops that where the NativeForms type is built differently (`ContextMenuStrip` is a
  component).
- **Enums** list every WinForms member with its NativeForms member, or none.
- The table has a `Version`; it goes up whenever a mapping changes meaning.

`WinFormsMappingTests` checks every name on both sides: NativeForms members against the toolkit catalog (a
designable control's mapped members must be in it) and assembly, WinForms members against the
`Microsoft.WindowsDesktop.App.Ref` reference assemblies, which the test project downloads as metadata
(nothing links WinForms, and it works on Linux). Another test fails when a public WinForms component class has
no entry. [winforms-import.md](winforms-import.md) is generated from the table: per type mapped, partial or
unsupported, with its properties and events, and the types NativeForms lacks. It is a generated file, main-only
like the others in `.github/generated-files.txt`: its test regenerates it into the test output folder by default,
fails when it is stale only with `NATIVEFORMS_ASSERT_GENERATED=1` (ci.yml on main), and
`NATIVEFORMS_REGENERATE_DOCS=1` rewrites the committed copy; `generate.yml` commits it on main after each landing.

#### Translate and compat tiers

NativeForms controls need not carry WinForms' names (#434, principle 7). A member the toolkit can do, but under
another shape, gets a **translation rule** (#512); one that needs behaviour too WinForms-specific for the
toolkit comes from the **compatibility package**.

A `WinFormsTranslation` is C# with placeholders, and the same rule serves `InitializeComponent` and
code-behind. `{target}` is the object the member belongs to, already rewritten:

| Part | For | Placeholders | Example |
| --- | --- | --- | --- |
| `Set` | an assignment: statements | `{value}`; `{value.0}`, `{value.1}` … the arguments of `new T(a, b)` | `ToolStripTextBox.Lines`: `{target}.Text = string.Join(Environment.NewLine, {value});` |
| `Get` | a read: one expression | | `ToolStripTextBox.Lines`: `({target}.Text.Length == 0 ? Array.Empty<string>() : {target}.Text.ReplaceLineEndings("\n").Split('\n'))` |
| `Event`, `Args` | a subscription: the toolkit event, and the arguments the original handler gets | `{sender}`, `{e}` of the toolkit event | `NotifyIcon.MouseClick`: on `Click`, `new MouseEventArgs(MouseButtons.Left, 0, 0, 0, KeyModifiers.None, 1)` |
| `Call` | a call: statements | `{0}`, `{1}` … the arguments | `MonthCalendar.SetDate`: `{target}.SetSelectionRange({0}, {0});` |

The handler keeps its WinForms signature; the importer subscribes it through an adapter lambda,
`tray.Click += (__sender, __e) => this.TrayClicked(__sender, new MouseEventArgs(...))`, and a lambda handler is
given its delegate type first. A receiver or value a rule writes twice is evaluated once, into a local, unless it
is a plain name or constant. A use the rule has no part for (a read of `SelectionRange`), a value in another shape
than the one `{value.0}` needs, and `-=` on an adapted event (the adapter cannot be removed again) are reported
as needing attention, and the compiler check keeps the statement under `#if WINFORMS_ORIGINAL`.

A **compat** member (`Control.UseWaitCursor`) keeps its shape: the importer adds `using Hawkynt.NativeForms.WinForms;`
to the file, qualifies an implicit `this`, and adds a `PackageReference` to `Hawkynt.NativeForms.WinForms` to the
converted project, but only when a converted file uses one. The package (`NativeForms.WinForms`) is C# 14
extension members on the toolkit's own types, plus shim types where a whole type is needed; it is AOT- and
trim-safe like the toolkit. Extension properties that need state keep it in `AttachedProperty<T>`, which stores
values in the control's lazy appearance slot, so a control that never uses the member pays nothing.

`WinFormsMappingTests` compiles every rule with typed placeholders, and every compat member through the package,
against the toolkit, so a rule that names a member the toolkit lacks fails with the row's name.

To map a member through a tier:

1. **Translate.** Add the row to the type's entry in `WinFormsMapping.Data.cs`, for example
   `Translate("SetDate", new() { Call = "{target}.SetSelectionRange({0}, {0});" }, "what differs")`,
   naming toolkit types as `Toolkit + "Name"` (`global::Hawkynt.NativeForms.Name`). Add a conversion test that
   compiles and, where it can, runs the converted code (`WinFormsTierTests`).
2. **Compat.** Add the member to `NativeForms.WinForms` as an `extension(ToolkitType target) { … }` member with the
   WinForms name and XML docs, keep any state in an `AttachedProperty<T>`, and test its WinForms behaviour headless
   (`WinFormsCompatTests`). Then add `Compat("Name")` to the table.
3. Do not commit `docs/winforms-import.md` or `WinFormsCoverage.baseline`: they are generated on main after the
   landing. A local run regenerates them into the test output folder; `NATIVEFORMS_REGENERATE_DOCS=1` rewrites
   the committed copies for a look.

Coverage only goes up (#467). `NativeForms.Design.Tests/Import/WinFormsCoverage.baseline` holds the summary
counts and, by name, every type that is not fully mapped and every member that is unsupported or not mapped
yet. A row that gets worse (a mapped member that is no longer listed, a mapped type that becomes partial)
fails the test and names it, also on a pull request; a row that gets better asks for the baseline to be
rewritten with `NATIVEFORMS_REGENERATE_DOCS=1`, which never writes a regression. By default the test only
writes the improved baseline into the test output folder, and only `NATIVEFORMS_ASSERT_GENERATED=1` (ci.yml on
main) fails on an improvement not committed yet; `generate.yml` rewrites it, so an improvement reaches the
baseline on main without a pull request committing it; a deliberate regression is an edit by hand, the one change a pull request makes to this
generated file, and shows in review. A third test names every *not mapped yet* member whose toolkit type already has one of the
same name and type, so a member added to the toolkit cannot be forgotten in the table.

#### Runtime API coverage

The table covers what the designer sets; [winforms-api-coverage.md](winforms-api-coverage.md) covers the rest of
WinForms (#435): every public and protected member of `System.Windows.Forms` and of the `System.Drawing` types
WinForms code uses, read from the reference pack, as *mapped* (the counterpart, the compatibility package or the
GDI+ shim has it), *rewritten* (a translation rule or a rewritten call), *out of scope* (with the reason) or
*missing*. Each import-corpus baseline counts the members its sample's sources use (`Entry | api | Member | count`
rows, written by `ImportCorpusTests`; a Visual Basic sample is counted on its C# conversion), and the report ranks
the missing members by those counts. Every missing member belongs to a group in `WinFormsApiCoverage.Groups.cs`
with the issue that closes it. `WinFormsApiCoverage.baseline` ratchets the statuses as `WinFormsCoverage.baseline`
does: when a member gets its counterpart or its mapping row, its status and the totals move and the baseline is
rewritten with `NATIVEFORMS_REGENERATE_DOCS=1`; a row that gets worse fails.

#### Defaults that differ

The WinForms designer never writes a value that equals WinForms' default, so a `MenuStrip` docked at the top
has no `Dock` line. Where NativeForms deliberately starts with another value (strips undocked, `ListView` in
`Details`, an unlimited `TextBox.MaxLength`), the row carries WinForms' default as a WinForms expression:
`Enum("Dock").DefaultDiffers(Forms + "DockStyle.Top")` (#546). `WinFormsDefaults` then adds
`this.menu.Dock = System.Windows.Forms.DockStyle.Top;` to `InitializeComponent`, at the top of the control's
block, for every control of the type (derived ones included) that the method does not assign it. It runs before
the fallbacks and the rewrite, so the statement converts like one the designer wrote, and the designer shows it
as a set value. A condition limits a row to controls that set one of the named members
(a button's or check box's `TextImageRelation` only with an image). The designed class itself counts as one
control when it derives from `Form` or `UserControl` directly: its defaults (`Form.StartPosition` as
`WindowsDefaultLocation`) open the block of its own `this.Member` assignments; a class deriving from another base
leaves them to that base. Each written-out default is a report entry.
`WinFormsMappingTests` checks that every such row is mapped, compiles as WinForms code and agrees with the
member's `[DefaultValue]`; [winforms-import.md](winforms-import.md#defaults-written-out) lists the rows.

A `TableLayoutPanel` differs in rules rather than in one value (a child's own size, hidden children, tracks without a
style, #1083). The rewrite sets `CellLayout = TableLayoutPanelCellLayout.WindowsForms` where a table is created: after the
designer's statement, in the object initializer in code, and as `DefaultCellLayout` in a class derived from it. Code that
adds children or styles later needs nothing further. See [the control's page](controls/tablelayoutpanel.md#cells-as-in-windows-forms).

The margins children start with differ the same way (#1139): 3 on every side in WinForms, none in the toolkit. The rewrite
sets `ChildSpacing = ContainerSpacing.WindowsForms` where a `FlowLayoutPanel` or a `GroupBox` is created (as above, with
`DefaultChildSpacing` in a derived class), and after the statement that turns on the `AutoSize` of a panel, a user control
or a form, the only place where those count margins. A child added later has its WinForms margin there too, and reads it. A
`GroupBox` also gets its `Padding` of 3. Elsewhere a `Margin` nobody assigned reads 0: each read in code is a report entry.

A `ToolStrip`, `MenuStrip`, `StatusStrip` or `BindingNavigator` gets the same `ChildSpacing` and its default `Padding`
(0, 0, 1, 0; 6, 2, 0, 2; 1, 0, 14, 0) the same way (#1165), so its items start where they did and those added later have
their WinForms margins; a tool strip or binding navigator also gets its default `GripStyle` of `Visible`. A strip that was a `MainMenu`, `ToolBar` or `StatusBar` keeps the toolkit's spacing: those had
other metrics.

The first child of a WinForms container is on top, and a child with `Dock = Fill` docks at its turn: siblings added before
it lie over it (#1165). The toolkit has the last child on top and fills what is left. The rewrite sets `ChildOrder =
ContainerChildOrder.WindowsForms` after the first `Controls.Add` of a form, panel, user control or group box where that
shows: a filling child added after a docked or a placed one, placed children that overlap, or docked children with a
filling one whose order code decides at run time (`Controls.Add`, `Dock` or `BringToFront` outside `InitializeComponent`).
A container filled only inside an expression lambda is reported with its line instead.

Left as documented differences, not written out: `MonthCalendar.FirstDayOfWeek` (WinForms follows the locale), `PictureBox.ErrorImage`
and `InitialImage` (WinForms' built-in bitmaps have no toolkit counterpart), theme colours where WinForms reports
system colours (`TreeView.LineColor`, the calendar and tool tip colours), `RichTextBox.MaxLength` (both
effectively unlimited), `MaskedTextBox.MaxLength` (the mask sets the length)
and `ComboBox.DropDownHeight` (the toolkit sizes the list by `MaxDropDownItems`).

### Fallbacks and the migration report

A migration never drops anything silently (#236). `WinFormsFallbacks.Apply` applies the fallback policy to one
form, its `.Designer.cs` and its code-behind, and adds an entry with file and line to a `MigrationReport` for
every change:

- **Controls without a counterpart** (`Chart`, `Splitter`) become a `Panel` with the
  same name. The statements a panel takes stay: bounds, docking, anchoring, children, colours, events. The field
  keeps the original type in `[MigratedFrom("System.Windows.Forms.DataVisualization.Charting.Chart")]`
  (`Hawkynt.NativeForms.ComponentModel`).
- **Components without a counterpart** (`PrintDocument`, `PageSetupDialog`), the field and every statement that
  uses it, are kept under `#if WINFORMS_ORIGINAL`.
- **Unsupported and dropped settings.** Some `InitializeComponent` statements cannot stay: an assignment,
  event hook-up or call that the table marks unsupported or dropped (`IsMdiContainer`,
  `LinkLabel.UseMnemonic`, `ImeMode`), or one a placeholder cannot take (`chart1.Palette`, `BeginInit`). Each
  moves to `partial void OnUnsupportedWinFormsMembers()` in the code-behind, under `#if WINFORMS_ORIGINAL`.
  The form compiles, the code is kept, and the report says where it went (`MainForm.cs:31`).
  The same assignment of a dropped setting in the code-behind (`grid.ImeMode = ImeMode.Disable;` in a user
  control's constructor) goes, and the report keeps it as adjusted; so does a subscription to a dropped event,
  with or without a receiver (`MenuStart += OnMenu;`, `this.MenuComplete -= OnMenu;`), whose handler is a method,
  a lambda or a delegate creation. One whose receiver or value calls or creates something stays for the compiler
  check to report.
- **`UseVisualStyleBackColor`** decides whether a `Button`, or a `CheckBox`/`RadioButton` with `Appearance.Button`, of
  the standard style shows its `BackColor`; NativeForms has only the colour (#1197). In `InitializeComponent` a
  `BackColor` goes when the switch is turned on after it, and so does `SystemColors.Control`, the default colour: the
  button keeps the platform's face, and the report says so. In code-behind, turning the switch on for a button with a
  `BackColor`, or giving it `SystemColors.Control`, becomes `ResetBackColor()`. `SystemColors.Control` stays where the
  code reads the colour, and a switch that is computed or turned off again needs attention. A flat or popup button shows
  its colour in Windows Forms whatever the switch says, and keeps it.
- **Code-behind** statements that use what a placeholder or a missing component lacks
  (`chart1.Series.Clear()`) stay where they are, under `#if WINFORMS_ORIGINAL`, and the report lists them as
  needing attention. That includes a statement that only names a missing component (`Show(printDialog1)`).
  An `if`, loop, `switch`, `using` or `lock` whose condition or expression uses one goes whole
  (`if (printDialog1.ShowDialog() == DialogResult.OK) { … }`), because its body would be left without it.
- **Shims** are only generated where their behaviour is clear; this pass generates none.

The pass handles fallbacks only; the rewrite of what the table maps (#238) adds its own mapped and adjusted
entries to the same report. The report has four outcomes: mapped, adjusted (with what), fallback (with which)
and needs attention (with why). It is written two ways:

- `ToMarkdown()`: one table per file, the entries needing attention first.
- `ToJson()`: the layout `MigrationReport.JsonSchema` (JSON Schema 2020-12) describes; a test checks the
  output against it.

`nativeforms-designer report migration.json` shows a report as a grid. The entries needing attention come
first, with a filter by outcome; double-click or Enter opens the entry's file.

An entry about a file the import converted from Visual Basic names the `.vb` file and line, and its
`convertedTo` names the line of the converted `.cs` file. Double-click opens that line, since the `.vb`
file is gone. An entry about a converted `.cs` file names, in its `convertedFrom`, the `.vb` line the code
came from. The converter tags each C# line it writes with its Visual Basic line. A line diff (Myers) carries
the tags through the later rewrites of the file: the semantic repair, the C# import, and statements moved
under `#if`.

## Not yet

The language services are not in the designer app yet: they attach to the code view (#204,
`CodeDocumentOpened`), which also has to bind the organize and format commands to its menu and keys, loads the workspace the `(Name)` row's semantic
rename needs, and applies a code-view rename's other files and file renames. Changes to an `.editorconfig` after the
ad-hoc workspace loaded are not picked up. Static
symbols are not drawn bold, because `CodeToken` carries a colour and no font style.

The code view (#204) has the editor without the language services yet, no caret position in the
status bar, and no resource files as documents. The shell (#202) has no Order group (z-order needs a reorder edit in the code
model), no clipboard commands, no import of resources on the Tools tab, no Bindings,
Find results or Graphs panes, and no anchor editing on the Layout tab. The Insert tab's groups are
ribbon buttons; the ribbon has no scrolling gallery control.

A control whose file sets no `Size` shows at its type's default size, the Windows Forms one for every
control WinForms has (a hand-written `Button` is 75×23); a toolkit-only type without a default shows as
0×0. Files the designer writes always set it.

The surface's Should items (#112): drops into SplitContainer panels and TableLayoutPanel cells,
reparenting by drag on the surface (the outline does it), z-order commands (which need a reorder edit in
the code model), and cut/copy/paste/duplicate. Guides are not saved with the form. On GTK a press on a
native widget of the live form (a `Button`) does not reach the surface, so such a control is selected
from the outline, by a rubber band, or at a zoom other than 100%, where the form is a picture.

The inspector's Should items (#113): modal editors for `Font`, `Image` and the collections (`Items`,
`Columns`, `TabPages`). `Font` and `Image` rows are read-only for now, and the collections, being
get-only, have no row yet. Also open: the default event from an attribute instead of
the built-in preference list; and reordering siblings in the outline.

The catalog's Should item (#111) is open: a `ShouldSerializeX()` method convention for defaults that
are not constants.
