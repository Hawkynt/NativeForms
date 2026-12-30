# PropertyGrid

> An owner-drawn two-column inspector: name/value rows grouped under collapsible category headers, each value cell edited by a typed inline editor — text, number, check box, tri-state, drop-down, flags flyout, 3×3 spatial picker, colour, date, time. Reflection-free: rows are delegate-driven, and an optional **source generator** builds them from attributes at compile time.

![PropertyGrid in the NativeForms demo](../screenshots/29-editors.png)

`Hawkynt.NativeForms.PropertyGrid` · strategy: **owner-drawn + hosted editors/pickers** · peer: `ICanvasPeer`

## Usage

Three ways to fill a grid, from most explicit to most automatic.

**1 — Typed rows (no attributes, no generator).** The editor, formatting and parsing are inferred from `T` at compile time:

```csharp
var grid = new PropertyGrid { Bounds = new(16, 36, 380, 380) };

grid.AddRow("Name",     () => model.Name,    v => model.Name = v,    category: "Appearance");
grid.AddRow("Accent",   () => model.Accent,  v => model.Accent = v,  category: "Appearance"); // Color -> ColorPicker
grid.AddRow("Visible",  () => model.Visible, v => model.Visible = v);                          // bool? -> tri-state
grid.AddRow("Width",    () => model.Width,   v => model.Width = v,   minimum: 0, maximum: 400);
grid.AddEnumRow("Mode", () => model.Mode,    v => model.Mode = v);                             // enum -> drop-down
```

**2 — Attribute-driven via the source generator.** Mark a non-nested `partial` class `[GridEditable]` and the generator emits a `PopulateGrid(PropertyGrid)` method — one row per public settable property, editor inferred from the type, metadata read from the attributes:

```csharp
[GridEditable]
public partial class WidgetSettings
{
    [GridCategory("Appearance")]
    [GridDescription("The caption shown on the widget.")]
    public string Name { get; set; } = "Save button";

    [GridCategory("Layout")]
    [GridRange(0, 400)]
    public int Width { get; set; } = 120;

    [GridDisplayName("Anchored edges")]
    public WidgetEdges Anchor { get; set; }   // [Flags] enum -> check-box flyout

    [GridIgnore]
    public string InternalKey { get; set; } = "";
}

// ...
var grid = new PropertyGrid();
grid.SelectedObject = settings;    // calls the generated PopulateGrid — no reflection at run time
```

A `[GridEditable]` class implements `IGridEditable`, which is what `SelectedObject` asks. Without the
`Grid*` attributes the generator reads `System.ComponentModel`'s `[DisplayName]`, `[Category]`,
`[Description]`, `[Browsable(false)]` (no row) and `[ReadOnly(true)]` (a read-only row), so a model written
for a WinForms property grid keeps its look. Implement `IGridEditable` by hand for a type the generator
cannot see.

**3 — Hand-built rows** for anything the inference cannot know, composed onto the same grid:

```csharp
grid.AddGridEnumRow("Dock", () => m.Dock, v => m.Dock = v,
    new[] { "", "Top", "", "Left", "Fill", "Right", "None", "Bottom", "" });   // 3x3 spatial flyout

grid.AddRow(new PropertyGridRow("Align", () => m.Align, v => m.Align = v)
{
    Editor = PropertyGridEditor.Align,   // 3x3 ContentAlignment picker
    Category = "Layout",
});
```

## Attributes

All six live in `Hawkynt.NativeForms` (declared in Core, so they compile with or without the generator). They are **inert metadata unless the generator is present** — see [Getting the generator](#getting-the-generator).

| Attribute | Target | Argument | Effect on the generated row |
|---|---|---|---|
| `[GridCategory]` | property | `string category` | The category header the row groups under. Rows without one land in `Misc`. |
| `[GridDescription]` | property | `string description` | Text shown in the grid's description strip while the row is selected. |
| `[GridDisplayName]` | property | `string name` | Overrides the row's displayed name (the property name is used otherwise). |
| `[GridEditable]` | class | — | Marks the model. The class must be **`partial`** and **non-nested**, or the generator reports `NFG001` and emits nothing. |
| `[GridIgnore]` | property | — | Excludes the member from the generated grid. |
| `[GridRange]` | property | `double minimum, double maximum` | Clamps a numeric row's committed value to the inclusive bounds. |

### Grid-column attributes

The same `[GridEditable]` marker also emits `PopulateColumns(DataGridView)`, so one annotated model
drives an inspector **and** a [`DataGridView`](datagridview.md). These attributes cover what a grid has
and an inspector does not. Following the `WindowsFormsExtensions` convention a dynamic rule names another
member rather than taking a delegate — but the generator resolves that name at **compile time**, so a
typo is a build error (`NFG002`) and a wrong-typed member is `NFG003`, not a silent no-op.

| Attribute | Target | Argument | Effect on the generated column |
|---|---|---|---|
| `[GridColumnKind]` | property | `DataGridViewColumnKind kind` | Overrides the kind inferred from the property type. |
| `[GridColumnReadOnlyWhen]` | property | `string propertyName` | Cells are read-only while the named `bool` property is true (`ReadOnlyCellSelector`). |
| `[GridColumnSortMode]` | property | `DataGridViewColumnSortMode mode` | The column's sort mode; `Automatic` makes the header clickable. |
| `[GridColumnWidth]` | property | `int width` | The column's starting pixel width. |
| `[GridColumnImage]` | property | `string propertyName` | Draws the `IImage` the named property yields beside the text (`ImageSelector`). |
| `[GridColumnImages]` | property | `string propertyName` | Draws the list of `IImage` the named property yields as a strip (`ImagesSelector`). |
| `[GridColumnImageSize]` | property | `int width, int height, bool keepAspectRatio = true` | Fixes the box the image is drawn into. |
| `[GridColumnOverlayImages]` | property | `string propertyName` | Stacks the list of `IImage` the named property yields as badges (`OverlayImagesSelector`). |
| `[GridColumnTextImageRelation]` | property | `TextImageRelation relation` | Which side of the text the image sits on. |
| `[GridRowHeightFrom]` | class | `string propertyName` | Row height from the named `int` property (`RowHeightSelector`). |
| `[GridRowHiddenWhen]` | class | `string propertyName` | Hides the row while the named `bool` property is true (`RowHiddenSelector`). |
| `[GridRowSelectableWhen]` | class | `string propertyName` | Row is selectable only while the named `bool` property is true (`RowSelectableSelector`). |

The image attributes name a property the same way the conditional ones do, and are resolved the same
way: the member must be a readable public property returning an `IImage` (or an `IReadOnlyList<IImage>`
for the list forms), or the build fails with `NFG002`/`NFG003`. The property producing the image is
usually itself `[GridIgnore]`d, since it feeds a column rather than being one.

Column kinds are inferred from the property type: `bool` → `Check`, any numeric → `NumericUpDown`,
`DateTime`/`DateOnly` → `DateTime`, `TimeOnly` → `TimePicker`, `Color` → `Color`, `IImage` → `Image`, an `enum` → `ComboBox`,
a `[Flags]` enum → `CheckedListBox`, anything else → `Text`. A settable property gets a `ValueSetter` so
grid edits write back; a get-only property yields a read-only column.

```csharp
[GridEditable]
[GridRowHiddenWhen(nameof(IsArchived))]
public partial class Order
{
    // A gate can be hidden from the UI and still be referenced by name.
    [GridIgnore] public bool IsArchived { get; set; }

    [GridColumnWidth(90)]
    [GridColumnSortMode(DataGridViewColumnSortMode.Automatic)]
    [GridColumnReadOnlyWhen(nameof(IsArchived))]
    public int Quantity { get; set; }
}

Order.PopulateColumns(grid);   // generated — static, since columns describe the type
```

The same marker also covers [`ListView`](listview.md): `PopulateColumns(ListView)` adds the Details-view
headers and the instance method `ToListViewItem()` builds a row whose sub-items line up with them, so
binding a list is one call.

```csharp
Order.PopulateColumns(list);
list.SetDataSource(orders, o => o.ToListViewItem());
```

Only **public, settable, non-static, non-indexer properties** become rows, and get-only ones whose object describes itself. The member attributes also *compile* on fields (their `AttributeUsage` permits it), but **the generator only walks properties** — a field carrying `[GridCategory]` is silently skipped. Expose it as a property, or add the row by hand.

### Getting the generator

The generator ships **inside the `Hawkynt.NativeForms` NuGet package** as an analyzer asset (`analyzers/dotnet/cs`). Referencing the package is all it takes:

```xml
<PackageReference Include="Hawkynt.NativeForms" Version="..." />
```

Nothing else to add, and no runtime cost — the emitted `PopulateGrid` is ordinary code calling the typed `AddRow` overloads below. Without the package's analyzer (for example a bare project reference to Core inside this repo), the attributes still compile and the typed builders still work; only `PopulateGrid` is not generated.

## API

### Editors

`PropertyGridEditor` selects the value cell's editing affordance. The typed `AddRow<T>` overload infers it from `T`:

| Member | Inferred from | Behavior |
|---|---|---|
| `Align` | — (explicit) | 3×3 flyout of `ContentAlignment` names, or of `PropertyGridRow.GridValues` when supplied. |
| `Boolean` | `bool` | Inline check box; a click toggles it. |
| `Choice` | `enum` (via `AddEnumRow`) | Drop-down list of `Choices`. |
| `Custom` | — (explicit) | Free-text field plus a "…" button; the button (or F4 / Alt+Down on the selected row) calls `PropertyGridRow.EditValue` with the current value and commits what it returns — `null` keeps the value. Without `EditValue`, or on a read-only row, there is no button. |
| `Color` | `Color` | Hosts the real [`ColorPicker`](colorpicker.md) over the cell — full mixer, numeric tabs, eyedropper. Values are hex: `#RRGGBB` for an opaque colour, `#RRGGBBAA` only when alpha < 255. An empty (or unparsable) value — no colour, "automatic" on an `AllowNull` row — shows a crossed-out swatch and `Strings.NoColor` (`(none)`). |
| `Date` | `DateOnly` | Hosts a [`DateTimePicker`](datetimepicker.md) with a calendar drop-down. |
| `DateTime` | `DateTime` | Hosts a [`DateTimePicker`](datetimepicker.md) in a date+time format. |
| `Flags` | `[Flags]` enum (via `AddFlagsEnumRow`) | Check-box flyout; the value is the comma-separated member set. |
| `Number` | any numeric type | Numeric text field, clamped to `Minimum`/`Maximum`; empty allowed when `AllowNull`. |
| `Password` | — (explicit) | The cell shows eight bullets whatever the value (an empty value shows none), so neither the secret nor its length is on screen; the editor masks what is typed. |
| `Text` | anything else | Free-text field. |
| `Time` | `TimeOnly` | Hosts a [`TimePicker`](timepicker.md). |
| `TriState` | `bool?` | Three-state check box cycling `True` → `False` → *(null)*. |

### `PropertyGrid` methods

| Name | Description |
|---|---|
| `AddEnumRow<TEnum>(name, get, set, category?, description?)` | Drop-down row over the enum's names. Reflection-free (`Enum.GetNames<TEnum>()`). |
| `AddEnumRow<TEnum>(name, get, set, displayName, category?, description?)` | The same with readable names: `displayName` (`Func<TEnum, string>`) names each member, the cell and the list show those names and a pick commits the member. Still reflection-free — no `[Description]` is read at run time. |
| `AddFlagsEnumRow<TEnum>(name, get, set, category?, description?)` | Check-box flyout over the members of a `[Flags]` enum, excluding the zero member. |
| `AddGridEnumRow<TEnum>(name, get, set, gridValues, category?, description?)` | 3×3 spatial flyout; `gridValues` maps the nine cells row-major, an empty string disabling a cell. |
| `AddRow(PropertyGridRow row)` | Appends a fully described row. |
| `AddRow<T>(name, get, set, category?, description?, minimum?, maximum?)` | Typed row: infers the editor and the value's formatting/parsing from `T`. Returns the created row. |
| `ClearRows()` | Removes every row and collapses state. |
| `CollapseAllGridItems()` | Collapses every category and every open row; a selected row inside a category is deselected. |
| `ExpandAllGridItems()` | Expands every category and every row that has rows below it, up to ten levels deep as in WinForms. An object that leads back to one open above it stays closed there. |
| `ResetSelectedProperty()` | Runs the selected row's `Reset`, putting its default back, and raises `PropertyValueChanged` when the value changed. Nothing happens without a selected row or without a `Reset` for it. |
| `EnsureVisible(PropertyGridRow row)` | Scrolls the least needed for `row` to be fully visible: nothing when it already is, otherwise it lands at the nearer edge. Expands a collapsed category or row holding it. Throws `ArgumentNullException` for `null`, `ArgumentException` for a row of another grid, `InvalidOperationException` for a row `RowFilter` hides. |

### `PropertyGrid` properties & events

| Name | Type | Default | Description |
|---|---|---|---|
| `CanShowCommands` | `bool` | `false` | Read-only: there is a command, so the commands pane can be shown, whatever `CommandsVisibleIfAvailable` says. |
| `ContextMenuDefaultLocation` | `Point` | — | Read-only: where a context menu opened from the keyboard appears, in screen coordinates — below the selected row's name, or at the top left of the rows. |
| `DrawFlatToolbar` | `bool` | `false` | The pressed sort button is a flat box framed in the accent colour instead of the platform's pushed button face. |
| `SortByCategoryImage`, `SortByPropertyImage` | `IImage?` | `null` | Protected, overridable: the pictures of the two sort buttons; `null` draws the grid's own glyphs. |
| `CanShowVisualStyleGlyphs` | `bool` | `true` | Category headers draw the platform's own expand glyph where it has one; off, the classic plus/minus box. |
| `Commands` | `Collection<PropertyGridCommand>` | empty | The links of the commands pane, between the rows and the description strip. A command has `Text`, `Execute` and `Enabled`; a click on an enabled link runs it. |
| `CommandsVisible` | `bool` | `false` | Read-only: the pane is shown (`CommandsVisibleIfAvailable` and at least one command). |
| `CommandsVisibleIfAvailable` | `bool` | `true` | Whether the commands pane shows when there are commands. |
| `HelpVisible` | `bool` | `true` | Whether the description strip is shown; hidden, the rows take its room. |
| `LargeButtons` | `bool` | `false` | Toolbar buttons with 32 px glyphs instead of 16 px. |
| `PropertySort` | `PropertySort` | `Categorized` | `NoSort` (one list, as added), `Alphabetical` (one list by name), `Categorized` (under headers in the order categories first appear, rows as added) or `CategorizedAlphabetical` (categories and rows by name). |
| `PropertySortChanged` | `event EventHandler` | — | Raised when `PropertySort` changes, from code or the toolbar. |
| `SelectedObject` | `object?` | `null` | The object shown: its rows come from `IGridEditable.PopulateGrid`, replacing the grid's rows; an object without `IGridEditable` shows none. |
| `SelectedObjects` | `object[]` | empty | Several objects: the rows they all have (same name and editor) are listed, showing the shared value (or nothing where they differ) and writing all of them; a row read-only on one is read-only. Open rows stay open and the selected row is kept, by name. |
| `SelectedObjectsChanged` | `event EventHandler` | — | Raised once when the selection changes; setting the same objects again only re-reads their rows. |
| `ToolbarVisible` | `bool` | `false` | The toolbar along the top: *Categorized* (switches to `CategorizedAlphabetical`, as in WinForms) and *Alphabetical*. |
| `PropertyValueChanged` | `event EventHandler<PropertyValueChangedEventArgs>` | — | Raised after an editor commits a value that actually changed; carries `Row` (also as WinForms' `ChangedItem`), `OldValue`, `NewValue`. Code builds the arguments with `(row, oldValue, newValue)` or WinForms' `(changedItem, oldValue)`, which reads the new value from the row. |
| `TopIndex` | `int` | `0` | The first visual line shown (category headers count as lines). Read-only; scrolled by the wheel, the arrow keys, `EnsureVisible` and `SelectedRow`. |
| `RowFilter` | `Predicate<PropertyGridRow>?` | `null` | Shows only the rows it accepts, without rebuilding them; a category with no row left loses its header, hidden rows are skipped by the arrow keys, and a selected row it hides is deselected. It is asked about the grid's own rows; the rows below one follow it. Assign it again (the same delegate will do) to re-evaluate. |
| `Rows` | `IReadOnlyList<PropertyGridRow>` | empty | The grid's own rows in insertion order; categories form from their `Category`. The rows below one are its `GridItems`. |
| `SelectedRow` | `PropertyGridRow?` | `null` | The selected row, or `null` when nothing is selected. Settable: a row of this grid is selected, its collapsed category (and the rows it is below) expanded and the row scrolled into view (`EnsureVisible`); `null` clears the selection. Throws like `EnsureVisible` for a foreign or filtered-out row. |
| `SelectedRowChanged` | `event EventHandler<SelectedRowChangedEventArgs>` | — | Raised once each time `SelectedRow` changes — by click, arrow key, a collapse or filter hiding it, or `ClearRows` — never when the same row is selected again. `OldSelection` and `NewSelection` carry the rows. |

#### Colours

Every colour is `Color.Empty` by default, which paints the theme's colour; they are stored together and
only allocated once one is set.

| Name | Paints |
|---|---|
| `ViewBackColor`, `ViewForeColor`, `ViewBorderColor` | The rows' background (default `BackColor`), their text, the frame around the grid. |
| `LineColor` | The category header rows and the name/value splitter. |
| `CategoryForeColor`, `CategorySplitterColor` | Header text; a line above every header but the first one shown (none by default). |
| `DisabledItemForeColor` | The value of a read-only row. |
| `SelectedItemWithFocusBackColor`, `SelectedItemWithFocusForeColor` | The selected row while the grid (or its inline editor) has the focus; without the focus it keeps the theme's selection. |
| `HelpBackColor`, `HelpForeColor`, `HelpBorderColor` | The description strip, its text and the line above it. |
| `CommandsBackColor`, `CommandsForeColor`, `CommandsBorderColor` | The commands pane, the separators between links and the line above it. |
| `CommandsLinkColor`, `CommandsActiveLinkColor`, `CommandsDisabledLinkColor` | A link (default the theme's accent), the link under the pointer, a disabled link. |

### `PropertyGridRow`

| Name | Type | Default | Description |
|---|---|---|---|
| `AllowNull` | `bool` | `false` | Whether an empty value is allowed (a null number, or the third state of a `TriState`). |
| `Category` | `string` | `"Misc"` | The category header the row groups under. |
| `Choices` | `IReadOnlyList<string>?` | `null` | Options for a `Choice` or `Flags` row. |
| `CreateGridItems` | `Func<IEnumerable<PropertyGridRow>>?` | `null` | Makes the rows below a hand-written row; asked once, when the row opens or its `GridItems` are read. |
| `Description` | `string?` | `null` | Shown in the description strip while the row is selected, word-wrapped to its width. |
| `Editor` | `PropertyGridEditor` | `Text` | Which editor the value cell uses. |
| `ErrorText` | `string?` | `null` | Why the value is in error. While non-empty the row shows a red "!" marker in its indent, and the description strip shows the text (in red, above the description) when the row is selected. Set by the grid when a commit is refused, cleared by the next successful commit; an application may set it too and then `Invalidate()` the grid. |
| `EditValue` | `Func<string, string?>?` | `null` | The application editor of a `Custom` row (a folder picker, a connection dialog): current value in, new value or `null` (keep) out. |
| `Get` | `Func<string>` | (ctor) | Reads the current value as display text. |
| `GridValues` | `IReadOnlyList<string>?` | `null` | The nine cell values of an `Align` row; `null` uses the `ContentAlignment` names. |
| `Maximum` | `double?` | `null` | Inclusive upper bound for a `Number` row. |
| `Minimum` | `double?` | `null` | Inclusive lower bound for a `Number` row. |
| `Name` | `string` | (ctor) | The name shown in the left column. |
| `Set` | `Action<string>?` | (ctor) | Commits an edited value; `null` makes the row read-only. An exception it throws refuses the value: the message becomes `ErrorText`. |
| `Validate` | `Func<string, string?>?` | `null` | Called before `Set`: `null` accepts the value, anything else is the error. A rejected value never reaches `Set`. |
| `Reset` | `Action?` | `null` | Puts the default value back for `PropertyGrid.ResetSelectedProperty`; `null` when the row has no default. |
| `Tag` | `object?` | `null` | Data the application keeps with the row. |

A row also reads as WinForms' `GridItem`: `Label` is the `Name`, `Value` what `Get()` reads, `GridItemType` is
`Property`, `Expandable`, `Expanded`, `GridItems` and `Parent` are the hierarchy described next, and `Select()` selects
the row in its grid (opening the rows it is below), returning `false` for a row in no grid or one the filter hides.
`GridItemCollection` lists items by
position and by label; `GridItemType` has WinForms' values.

### Rows that open

A row whose value has properties of its own opens into child rows: a click on its glyph or `Expanded = true` shows
them, one indent further in. Editing one updates the parent's value, and `PropertyValueChanged` carries the child.

```csharp
grid.AddRow("Font",   () => model.Font,   v => model.Font = v);     // Name, Size, Bold, Italic, Strikeout, Underline
grid.AddRow("Margin", () => model.Margin, v => model.Margin = v);   // All, Left, Top, Right, Bottom
grid.AddRow("Server", () => model.Server, v => model.Server = v);   // a [GridEditable] or [Bindable] object: its rows

grid.Rows[0].Expanded = true;
grid.SelectedRow = grid.Rows[0].GridItems["Size"];

grid.AddRow(new PropertyGridRow("Limits", () => "…") { CreateGridItems = () => [cpuRow, memoryRow] });   // by hand
```

| The value | Its rows | Its text |
|---|---|---|
| `Size`, `SizeF`, `Point`, `PointF`, `Rectangle`, `RectangleF` | the coordinates and extents | `10, 20` |
| `Padding` | `All` (`-1` while the sides differ), `Left`, `Top`, `Right`, `Bottom` | `3, 3, 3, 3` |
| `Font` | `Name`, `Size` (points), `Bold`, `Italic`, `Strikeout`, `Underline` | `Segoe UI, 9pt, style=Bold` |
| an `IGridEditable` object (`[GridEditable]`) | the rows its `PopulateGrid` adds | read-only |
| an object with its own descriptors (`ICustomTypeDescriptor`) | one per browsable descriptor, with its description and reset | read-only |
| an `IBindableItem` object (`[Bindable]`) | one per browsable generated member | read-only |

- The texts are WinForms', with the current culture's numbers and list separator, and can be typed into the parent.
- A child of a value type writes the whole value back through the parent, its `Validate` included; a refusal becomes the
  child's `ErrorText`. A child of an object writes the object. Without a `Set` on the parent, the parts of a value type
  are read-only.
- The generator also adds a row for a **get-only** property whose object describes itself, as WinForms shows one.
- Child rows keep their own order whatever `PropertySort` says, and belong to the parent's category.
- The rows are made when they are first needed. After a commit, a row that leads to another object shows that one's
  rows, and what was open stays open by name; an object the application replaces itself shows after `SelectedObject` is
  set again.
- Closing a row that holds the selected one selects it instead.
- **Keyboard.** Right opens the selected row, then goes to its first child; Left closes it, or goes to its parent. The
  numeric pad's plus and minus open and close.

## Notes

- **Default size.** A new property grid is 130×130, the Windows Forms `DefaultSize`.
- **Reflection-free by construction.** Rows are delegates; the generator resolves attributes from the Roslyn symbol model at compile time. Nothing in the running app touches `System.Reflection`, so the grid is trim- and NativeAOT-safe.
- Category headers collapse on click. Rows are keyboard-navigable (arrows), and Enter or F2 activates the selected row's editor.
- The rows scroll by whole lines: the mouse wheel moves three, and the arrow keys keep the selection in view. There is no scroll bar.
- The splitter between the name and value columns is draggable.
- A name wider than its column ends in an ellipsis; resting the pointer on it shows the whole name as a tooltip (with the `ToolTip` component's delays). Names that fit get no tip.
- **The description strip** has room for the selected row's name and two description lines in the grid's font, and is never shorter than 46 px scaled to the DPI. Descriptions word-wrap to the strip's width (explicit line breaks are kept) and lines that do not fit are left out whole rather than painted half-clipped. The wrapped lines are cached, so repainting allocates nothing.
- A row whose `Set` is `null` renders in the disabled text colour and never opens an editor.
- A `Number` row rejects unparseable input by keeping the previous value rather than throwing.
- **Validation.** A commit runs `Validate`, then `Set`. When either refuses the value (a non-null `Validate` result, or any exception from `Set`), the value is unchanged, no `PropertyValueChanged` is raised, the reason lands in `ErrorText`, and the inline editor stays open on the rejected text; a click elsewhere leaves it open too. Escape drops the text and the error it raised. A layout change (scroll, collapse, filter, resize) closes the editor but keeps the error. The typed `AddRow<T>` rows let parse failures and setter exceptions through, so their reasons show the same way.
- Colour, date and time rows **reuse the toolkit's own controls** rather than reimplementing pickers — one colour UI, one calendar, one clock across the library.

## Differences from WinForms

`System.Windows.Forms.PropertyGrid` reflects over `SelectedObject` and drives editing through `TypeDescriptor`, `TypeConverter` and `UITypeEditor`. None of that exists here: it is reflection-based and therefore incompatible with the trim/AOT goal. `SelectedObject` and `SelectedObjects` exist, but the object describes itself through `IGridEditable` — which the generator implements for a `[GridEditable]` class — instead of being reflected over. There is no `TypeConverter` lookup (an expandable value opens by its own description, see [Rows that open](#rows-that-open)) and no `UITypeEditor` extensibility point. The modal `UITypeEditor` case — a "…" button opening a dialog — is the `Custom` editor with an `EditValue` delegate; `PasswordPropertyText` is the `Password` editor.

The other differences:

- **Defaults.** `ToolbarVisible` is `false` and `PropertySort` is `Categorized` in the order rows are added; WinForms shows the toolbar and sorts by category and name. WinForms' designer writes neither default, so an imported grid shows no toolbar and keeps the generated row order unless its code sets them.
- **Tabs.** There is one view, so `PropertyTabs`, `SelectedTab`, `CreatePropertyTab`, `RefreshTabs`, `ShowEventsButton` and `PropertyTabChanged` have no counterpart; the toolbar has no *Property Pages* button and is no `ToolStrip`, so there is no `ToolStripRenderer` to set.
- `BrowsableAttributes` filters reflected properties; filter rows with `RowFilter`.
- **Commands.** WinForms fills the commands pane with the selected component's designer verbs; here the application adds `PropertyGridCommand`s.
- `SelectedGridItemChanged` is `SelectedRowChanged`, and `SelectedGridItem` is the same as `SelectedRow`; the selections are rows, which read as grid items (`Label`, `Value`). The importer turns an `OnSelectedGridItemChanged` override into one of `OnSelectedRowChanged`.

**Importing.** The WinForms importer maps every member natively. A class of the converted project that is assigned to `SelectedObject` or `SelectedObjects` is marked `[GridEditable]` (and `partial`), so the generator describes it, and so is the class of each of its properties with an `ExpandableObjectConverter`, which then opens into rows of its own; any other object (a control, a framework type, an `object`-typed value) is reported, as it shows no rows until it implements `IGridEditable`.

## Not yet implemented

See [docs/PRD.md](../PRD.md) §7.10: multiline-string editing (Alt+Enter drop-out to a multi-line editor), and the generator turning enum-member display attributes into an `AddEnumRow` display-name delegate at compile time.

**Driving a [`DataGridView`](datagridview.md) or a [`ListView`](listview.md) from the same attributes** ships: one `[GridEditable]` model emits `PopulateGrid(PropertyGrid)`, `PopulateColumns(DataGridView)`, `PopulateColumns(ListView)` and `ToListViewItem()`, so the same annotations give you an inspector, a grid and a list. The remaining parity items — click behaviour, per-cell styling and conditional images — are specified in [PRD §16](../PRD.md#16-attribute-driven-grids--lists--extend-the-generator-to-datagridview).
