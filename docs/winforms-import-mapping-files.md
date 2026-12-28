# Importing WinForms: mapping files

The WinForms importer knows the System.Windows.Forms controls from its built-in table
([the mapping](winforms-import.md)). Third-party controls come in through mapping files: JSON files that
say, for each vendor type, which NativeForms type it becomes and what happens to each of its properties,
events and methods. They use the same vocabulary and the same template engine as the built-in table, which
round-trips through this format (`WinFormsMappingFileTests`).

The designer ships files for ScintillaNET, DockPanel Suite, Krypton (both namespaces),
ObjectListView, MetroFramework and the FarsiLibrary tab strip. [Third-party suites](winforms-import-third-party.md) lists what each covers.
The shipped files were written from each library's public API names only. No library code was copied.

## Why JSON

`System.Text.Json` is part of .NET. Reading JSON adds no dependency, needs no reflection and stays trim
and NativeAOT safe. YAML would need a third-party parser, and XML is more verbose for this data. The reader
accepts `//` and `/* */` comments and trailing commas. Editors that support JSON Schema complete and check
the settings through [`schemas/winforms-mapping.schema.json`](schemas/winforms-mapping.schema.json):
point a file's `$schema` at it.

## Where files come from

Each place overrides the ones before it:

1. the built-in table;
2. the files shipped with the designer, in `mappings/` next to its assemblies;
3. the user's own, in `NativeForms/mappings` under the application data folder (`~/.config` on Linux,
   `%APPDATA%` on Windows);
4. the project's own, in `.nativeforms/mappings` next to the solution and next to the project;
5. the files or folders named for one import: `--mapping <file|directory>` (repeatable) on
   `nativeforms-designer import`, or `ProjectImportOptions.Mappings` (`WinFormsMappingSources`).

A folder is read in file-name order. A later file overrides the type settings it states (`target`, `base`,
`note`, ...), and replaces members by `source` and enum members by name. Everything else it leaves as it
was. A project can therefore fix one member of a shipped mapping without copying the file. The report
lists every file that was not shipped, with its version and the number of types and enums it holds.

```sh
nativeforms-designer import Shop.sln --mapping ../mappings/vendor.json --mapping ../more-mappings
```

## A suite imported as source

A mapping applies to types that come from the suite's package or assembly. Where the project itself, or a
project it references, declares a type a file lists, that type is converted from its source like any other,
its uses keep it, and the entry does not apply; this holds for the files of every place above. The report
says so once per suite and project. Another project of the same solution that references the package is mapped.

## Errors

A file that does not match the format stops the import before anything is written. Every problem is
listed as `file(line,column): message`, for example
`vendor.json(15,17): 'renamed' is no kind; use same, rename, convert, translate, compat, drop or unsupported.`.
The reader checks the following:

- unknown settings and wrong value types;
- names that are not C# names;
- a kind without what it needs, such as `rename` without `target`, `unsupported` without `fallback`, or
  `translate` without a `rule`;
- template placeholders that are not allowed in their place, and templates that do not parse as C#;
- duplicates within a file.

After all files are merged, every `base` must have an entry, either built in or in some file. A type
without a `target` needs a `fallback` and a `note`.

## The format

```jsonc
{
  "$schema": "https://github.com/Hawkynt/NativeForms/blob/main/docs/schemas/winforms-mapping.schema.json",
  "format": 1,                         // the format version; this reader understands 1
  "name": "Vendor",                    // the suite, for the report
  "version": 3,                        // the file's own version, for the report
  "namespaces": ["Vendor"],            // optional: by default the namespaces of the types listed
  "packages": {
    "remove": ["Vendor.Controls"],     // PackageReference or Reference names a converted project drops
    "add": [{ "id": "Vendor.Shim", "version": "1.0.0" }]
  },
  // "port": "Hawkynt.NativeForms.FastColoredTextBox",   // a package of the toolkit that ports the suite, see below
  "types": [
    {
      "source": "Vendor.Grid",                   // the vendor's full type name
      "base": "System.Windows.Forms.Control",    // inherits that entry's members
      "target": "DataGridView",                  // a simple name is in Hawkynt.NativeForms
      "note": "The vendor's grid.",
      "properties": [
        "ReadOnly",                              // same name, same meaning
        { "source": "Caption", "kind": "rename", "target": "Text" },
        { "source": "Values.Text", "kind": "rename", "target": "Text" },
        { "source": "Lines", "kind": "rename", "target": "CellBorderStyle", "conversion": "enum" },
        { "source": "AllowEdit", "kind": "translate", "type": "bool",
          "rule": { "set": "{target}.ReadOnly = !{value};", "get": "!{target}.ReadOnly" } },
        { "source": "Skin", "kind": "drop", "note": "NativeForms draws the platform theme." },
        { "source": "DataMember", "kind": "unsupported", "fallback": "conditionalCode", "note": "No currency manager." }
      ],
      "events": [
        { "source": "RowClick", "kind": "rename", "target": "CellClick", "conversion": "eventArgs", "args": "DataGridViewCellEventArgs" }
      ],
      "methods": [
        { "source": "ClearRows", "kind": "translate", "rule": { "call": "{target}.Rows.Clear();" } },
        { "source": "ISupportInitialize.BeginInit", "kind": "drop", "note": "Nothing to bracket." }
      ]
    },
    { "source": "Vendor.RowEventArgs", "target": "DataGridViewCellEventArgs" },
    { "source": "Vendor.Ribbon", "fallback": "placeholder", "note": "No ribbon yet." }
  ],
  "enums": [
    { "source": "Vendor.GridLines", "target": "Hawkynt.NativeForms.DataGridViewCellBorderStyle",
      "members": { "None": "None", "Both": "Single", "Dotted": null } }
  ]
}
```

A suite the toolkit ports has `port` instead of `types` and `enums`: the port has the suite's own namespaces and
types, so the application's code keeps them. The import binds the code against the original's public API, which ships
with the designer, checks the result against the port, reports each member the port lacks, and swaps the packages. The
ports are `Hawkynt.NativeForms.FastColoredTextBox`.

### Types

| Setting | Meaning |
| --- | --- |
| `source` | The vendor's full type name. |
| `base` | A WinForms type or another entry. The type inherits its members unless `inheritsMembers` is `false`. Follow the vendor's own hierarchy, so that shared members such as palettes are listed once on the base entry. |
| `target` | The NativeForms type. A simple name is in `Hawkynt.NativeForms`; a dotted name (`System.EventArgs`) stays as written. |
| `fallback` | For a type without `target`: `placeholder` (a panel that keeps name, bounds and children, for a control) or `conditionalCode` (the field and its statements kept under `#if WINFORMS_ORIGINAL`, for a component). |
| `note` | Why, for the report. |
| `isBase` | Only a base for other entries, such as `VisualControlBase`. |
| `inheritsMembers` | `false`: only the members listed here. |

An entry for an event-args type, such as `Vendor.RowEventArgs` → `DataGridViewCellEventArgs`, renames the
type in handler signatures.

### Members

A member is a name (`"ReadOnly"`: the same member) or an object. A member WinForms only reads, such as a
grid's `SelectedRows`, is listed like any other; the toolkit's member needs a getter, and a setter only
where WinForms has one. A `source` can be a dotted path
(`Values.Text`, `Panel.Controls.Add`). A longer path wins over a shorter one, and a path below a dropped or
unsupported member (`StateCommon.Back.Color1`) goes with it.

| `kind` | Needs | What happens |
| --- | --- | --- |
| `same` | – | Kept as written. |
| `rename` | `target` | Written under the toolkit's name; `conversion` converts the value. |
| `convert` | `conversion` | Same name, converted value: `enum`, `font`, `image`, `cursor`, `uri`, `shortcut`, or `eventArgs` with `args` for an event. |
| `translate` | `rule` | Rewritten through a template, in `InitializeComponent` and in code-behind. |
| `compat` | – | Kept and served by the `Hawkynt.NativeForms.WinForms` package. |
| `drop` | `note` | Left out; the note says why nothing is lost. |
| `unsupported` | `fallback`, `note` | Kept under `#if WINFORMS_ORIGINAL` (`conditionalCode`). The note tells what to do instead. |

A `conversion` names a converter built into the import; a file cannot define one. `shortcut` turns a .NET
Framework `Shortcut` (`CtrlShiftF1`) into the `Keys` chord it names (`Control | Shift | F1`), as
`MenuItem.Shortcut` does.

`type` states the member's type (a property) or its parameter types, comma-separated (a method). The
vendor's assembly is not referenced, so the checks would not know it otherwise. `note` goes into the
report.

`default` is the vendor's default, as a C# expression, where NativeForms starts with another value. The
designer never writes a value equal to its default, so the import writes this one out for every instance
that leaves the member unset. `defaultWhen` lists members of which `InitializeComponent` must assign one
first, because the default changes nothing without them (a button's `TextImageRelation` without an image).

### Rules

| Rule | Is | Placeholders |
| --- | --- | --- |
| `set` | statements for a write | `{target}`, `{value}`, `{value.N}` (the Nth argument of `new T(...)`) |
| `get` | an expression for a read | `{target}` |
| `event` + `args` | the toolkit event a handler subscribes to, and an expression for the original arguments | `{target}`, `{sender}`, `{e}` |
| `call` | statements for a call | `{target}`, `{0}`, `{1}`, ... |
| `structure` | what the built-in conversion of a control .NET removed does with the member, alone | – |

`structure` is for members no template can express, which the conversion of `MainMenu`, `ContextMenu`,
`MenuItem`, `ToolBar`, `ToolBarButton`, `StatusBar`, `StatusBarPanel` and the `DataGrid` types rewrites
from the whole `InitializeComponent` (one `Click` handler per tool bar button, a caption label above a
grid). The rule only says what that code does, so a file can restate or reword it for those types and no
other: `{ "source": "DropDownArrows", "kind": "translate", "rule": { "structure": "..." } }`.

A receiver or value that a rule uses more than once is evaluated once, into a local. A call whose argument
count differs from the rule's is reported and left as written. A method has one rule, so it covers one
overload. The method `new` stands for the type's constructor: its `call` is the expression that makes the
toolkit object (`new TabPage({0}) { Controls = { {1} } };`). An event's handler gets the sender and `args`;
one that takes the arguments alone, as some vendors' own delegates do, gets `args` alone.

## Third-party types without a mapping

For a designer field of a third-party type that no file maps, the report gives a line with the field, its
type, file and line. It also gives one summary per vendor, such as *Vendor (third-party): 2 type(s) without
a mapping*. The summary lists each type with its number of fields and member uses (`AllowEdit ×2, ...`).
A type that lies in a mapped suite's namespaces but has no entry becomes a placeholder when the form places
it. Otherwise its field is kept under `#if WINFORMS_ORIGINAL`, and the note names the suite's file.

## Writing a file

Start from a shipped file. Map the types the project's designer files use, and check the converted form
in the designer. A mapping is complete when the report has no *needs attention* entry for the suite. The
shipped files get the same checks as the built-in table (`WinFormsShippedMappingTests`). Every target,
renamed member and enum member must exist in the toolkit, and every rule must compile against it.
