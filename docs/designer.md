# Designer: the `.Designer.cs` code model

> How the visual designer reads a form's `.Designer.cs` and writes it back without losing a byte it did not mean to change.

This page covers the code model, the first part of the designer (epic #115, issue #110). The design-time
catalog, the design surface, the property grid and the designer app follow in #111–#114.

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
only. Core and apps never reference it, so Roslyn never reaches a shipped app, and it does not have
to be trim or NativeAOT safe. It is not packed yet; the designer app (#114) will ship it.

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
`isEnumType` callback. Without one, it recognizes the toolkit's enums and the common Windows Forms
ones by name, and the design-time catalog (#111) will replace that list. An assignment whose value is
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

## Not yet

Moving content that is not UI out of `.Designer.cs` is the remaining part of #110. That covers foreign
members, a customized `Dispose`, and `Foreign` statements, which go into
`partial void OnComponentsInitialized()` in `MyForm.cs`, with a save report. The model already
classifies `Foreign` statements and keeps them in place, so nothing is lost meanwhile.
