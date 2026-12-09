# Designer: code model, design-time catalog and design surface

> How the visual designer reads a form's `.Designer.cs` and writes it back without losing a byte it did not mean to change, how it knows the controls it designs without reflection, and how the design surface edits them.

This page covers the first three parts of the designer (epic #115): the code model (#110), the
design-time catalog (#111), including [custom controls in the designer](#custom-controls-in-the-designer),
and the [design surface](#the-design-surface) (#112). The property grid and the designer app follow in
#113 and #114.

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
and it does not have to be trim or NativeAOT safe. It is not packed yet; the designer app (#114) will
ship it.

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
| `Opaque` | UI initialization outside the subset (it touches a component): `this.button1.Text = Strings.Ok;`, `this.grid.Columns.Add(MakeColumn());`, a lambda handler, a loop over a component |
| `Foreign` | a statement that touches no component: `LoadSettings();`, `_cache = new();`, logging |

Readable values (`DesignValueKind`) are literals, `null`, enum members (including `|` flags and the
casts Windows Forms writes around them), `Color.Name` / `SystemColors.Name` / `Color.FromArgb(...)`,
`new Point/PointF/Size/SizeF/Rectangle/Padding/Font(...)` with constant arguments, and references to
other components (`this.AcceptButton = this.okButton;`).

`DockStyle.Fill` and `Strings.Ok` have the same syntax. `Parse` therefore takes an optional
`isEnumType` callback. Without one, it asks the generated toolkit catalog
(`ToolkitCatalog.IsEnumType`, [below](#the-design-time-catalog)), so the list of enums is never kept by
hand. Pass `DesignerCatalog.Combine(...).IsEnumType` to include third-party enums. An assignment whose value is
not readable is `Opaque`: it is kept and shown, but `SetProperty`/`RemoveProperty` on that property
throw (it is read-only).

Names are kept unescaped (`class`, `knöpfchen`). Keywords are written escaped (`this.@class`).

The type header (`DesignTypeHeader`) is copied verbatim: name, type parameters, constraints,
modifiers, attributes, base type, namespace and containing types. `RootType` maps the base list to
`Form` or `UserControl`. A `.Designer.cs` without a base list (the usual case) is a `Form`.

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

Shape what the designer shows with three attributes. They are metadata only, so trimming removes them
from an app that never builds a catalog:

```csharp
[DesignerCategory("Gauges")]                     // toolbox group; default Controls or Components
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

The surface edits a document through the catalog. Every change is a `DesignDocument` command, so the
file stays the single source of truth:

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
| `DesignScene` | The live picture: real toolkit controls created by the catalog, under a `Panel` standing in for the form's client area (`ClientSize`, else `Size`, else 300×300). The toolkit's Dock/Anchor engine lays them out. Event handlers are never wired, so clicks, focus and timers do nothing. `Visible = false` is not replayed, because the designer shows hidden controls. Values outside the readable subset (a `Font`, opaque code) keep their defaults. Unknown types show as a `DesignPlaceholder`. Components without a parent are listed in `Tray`. Hit-testing, bounds and drop containers work in surface coordinates, with the origin at the form's top-left. |
| `DesignValueConverter` | Turns a `DesignValue` back into an object: literals, enums (flags and casts included), `Color`/`SystemColors`/`FromArgb`, `Point`/`Size`/`Rectangle`/`Padding`/`…F` and component references. |
| `DesignSelection` | The selected names. The first is the primary; the form is only ever selected alone. |
| `DesignGeometry` | The 8 grips (7 px), which grips the dock allows, resize maths with a minimum size, and grid steps. |
| `SnapEngine` | Pulls moving edges onto sibling and container edges within 4 px and reports the snap lines. |
| `DesignNames` | The first free `button1`, `button2`, … for a type. |
| `DesignSurface` | Pointer and key input, drags, drops, deletion, undo and redo. It raises `SceneChanged` and `AdornersChanged`. |
| `DesignSurfaceView` | The thin host: the live form at `FormOffset`, the adorners as small opaque controls over it (so they draw over native widgets on every backend), and the tray below. It routes the input of every child to the surface. |

The scene is rebuilt from the document after every change. While a drag is in progress, only the live
controls move. The document is written once, on release.

### Mouse and keyboard

| Input | Effect |
|---|---|
| Click | Selects the control under the pointer. On the form's empty area, selects the form. |
| Shift+click / Ctrl+click | Adds to the selection (as primary) / toggles a control in or out of it. |
| Drag a control | Moves the selection, one undo step. Docked controls stay. The children of a selected container move with it. The drag starts after 3 px. |
| Drag the container glyph | Moves a selected container (the square above its top-left corner). |
| Drag a grip | Resizes. Disabled grips (hollow) would fight the dock: none for `Fill`, only the free edge for an edge dock. The form has its right, bottom and corner grips, and writes `ClientSize` (or `Size` when the file uses only that). |
| Drag on the form's empty area | Rubber band: selects the form's controls it touches. |
| Arrows / Ctrl+arrows | Move by 1 px / to the next grid line. A run of presses is one undo step. |
| Shift+arrows / Ctrl+Shift+arrows | Resize at the right or bottom edge, by 1 px / to the next grid line. |
| Delete | Removes the selection and its children. |
| Escape | Cancels a drag in progress, otherwise selects the container of the primary selection. |
| Ctrl+Z / Ctrl+Y, Ctrl+Shift+Z | Undo / redo. |
| Toolbox drop | `Drop(type, point)`, or drag a `DesignerTypeInfo` or a type name onto the view. The control gets a unique name and goes into the deepest container under the point: the form, a `Panel` (tab pages, flow and table panels) or a `GroupBox`. It is created with its `Location`, `Name` and `Size` (its own default, or 75×23 when it has none). A non-visual type goes to the tray. |

`LayoutMode` chooses `SnapLines` (the default: edges within `SnapThreshold` px of a sibling's or the
container's edge snap, and the lines show), `SnapToGrid` (to `GridSize`, 8×8) or `None`. A property that
opaque code writes cannot be changed. The edit is then refused, and `LastError` says why.

## Not yet

The surface's Should items (#112): snap lines to text baselines and margin spacing, drops into
SplitContainer panels and TableLayoutPanel cells, reparenting by drag, z-order commands (which need a
reorder edit in the code model), cut/copy/paste/duplicate, and drawn grid dots.

Moving content that is not UI out of `.Designer.cs` is the remaining part of #110. That covers foreign
members, a customized `Dispose`, and `Foreign` statements, which go into
`partial void OnComponentsInitialized()` in `MyForm.cs`, with a save report. The model already
classifies `Foreign` statements and keeps them in place, so nothing is lost meanwhile.

The catalog's Should items (#111) are open: a `ShouldSerializeX()` method convention for defaults that
are not constants, and a per-type `[DesignerIcon]` key (the icon key is the simple type name for now).
