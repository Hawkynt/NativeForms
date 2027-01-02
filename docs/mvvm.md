# MVVM and data binding

> Pattern-agnostic binding primitives in `Hawkynt.NativeForms.ComponentModel` — `ObservableObject`,
> `RelayCommand`, `PropertyBinding<T>`, `ObservableList<T>` — built entirely on delegates so they
> survive trimming and NativeAOT.

## Design stance

NativeForms does not impose a UI pattern. MVVM, MVC and MVP all sit on the same two mechanisms:
plain .NET events on controls (`Click`, `TextChanged`, `SelectedIndexChanged`, …) and delegate-based
bindings. A view-model binds through `PropertyBinding<T>` and `ICommand`; a controller or presenter
subscribes events and pushes state back through the same properties. Nothing in Core knows which
pattern you chose.

The binding layer is reflection-free by design. Classic WinForms binding resolves `"PropertyName"`
strings through `TypeDescriptor`/`PropertyDescriptor` at runtime — reflection metadata the trimmer
cannot see, so it either breaks under trimming or forces everything to be kept. NativeForms instead
takes compiled delegates: you hand the binding a `Func<T>` to read and an `Action<T>` to write, both
checked by the compiler and both visible to the linker. Strings appear in exactly one place — the
`INotifyPropertyChanged` event filter, supplied via `nameof(...)` so it is compile-checked too — and
are never used to look up a member. `Expression<>` trees are equally off the table: they are
interpreted under NativeAOT. Plain `Func<>`/`Action<>` only.

## ObservableObject

The base class for view-models and models. It implements both `INotifyPropertyChanged` and
`INotifyPropertyChanging`; property names arrive through `[CallerMemberName]` at compile time. An
instance costs its own fields plus two (usually null) event slots.

`SetProperty` assigns only when the value differs, raising `PropertyChanging` before and
`PropertyChanged` after the write, and returns whether a change occurred — useful for chaining
notifications for derived properties, as the demo's counter does:

```csharp
using System.Windows.Input;
using Hawkynt.NativeForms.ComponentModel;

public sealed class CounterViewModel : ObservableObject
{
    private int _count;

    public CounterViewModel() => this.Increment = new RelayCommand(() => ++this.Count);

    public int Count
    {
        get => _count;
        set
        {
            if (!this.SetProperty(ref _count, value))
                return;

            // Display derives from Count — notify it so bindings watching it re-read.
            this.OnPropertyChanged(nameof(this.Display));
        }
    }

    public string Display => _count == 0 ? "Click the button." : $"Clicked {_count} time(s).";

    public ICommand Increment { get; }
}
```

| Member | Description |
|---|---|
| `event EventHandler<DataErrorsChangedEventArgs>? ErrorsChanged` | Raised when a property's validation error is set or cleared. |
| `event PropertyChangedEventHandler? PropertyChanged` | Raised after a property changes. |
| `event PropertyChangingEventHandler? PropertyChanging` | Raised before a property changes. |
| `protected bool SetProperty<T>(ref T field, T value, [CallerMemberName] string? propertyName = null)` | Assigns if different, raising changing/changed around the write; returns whether a change occurred. |
| `protected void OnPropertyChanged([CallerMemberName] string? propertyName = null)` | Raises `PropertyChanged` for the calling property. |
| `protected void OnPropertyChanging([CallerMemberName] string? propertyName = null)` | Raises `PropertyChanging` for the calling property. |
| `protected void SetError(string propertyName, string? error)` | Sets (or, with null/empty, clears) the property's single validation error — the `INotifyDataErrorInfo`-style hook, zero storage while everything is valid. |
| `string? GetError(string propertyName)` | The property's current validation error, or `null` while valid. |

## RelayCommand and RelayCommand&lt;T&gt;

An `ICommand` that forwards to delegates — the standard way a view-model exposes an action to a
button. `RelayCommand` ignores the command parameter; `RelayCommand<T>` casts it to `T?` and passes
it to both delegates. `CanExecute` returns `true` when no guard was supplied. When the guard's
answer may have changed, call `RaiseCanExecuteChanged()` so bound controls re-query it.

Commands attach directly to the click surfaces: `Button.Command` (with `CommandParameter`) executes
on click and puts `Enabled` under the command's guard — `CanExecute` is applied immediately and
re-applied on every `CanExecuteChanged` — and `ToolStripItem.Command` and `SplitButton.Command` do
the same for menu/toolbar items and split buttons. Wiring the click event by hand remains
equivalent:

```csharp
button.Command = viewModel.Increment;          // preferred: enable/disable follows CanExecute
button.Click += (_, _) => viewModel.Increment.Execute(null); // manual alternative
```

| `RelayCommand` member | Description |
|---|---|
| `RelayCommand(Action execute, Func<bool>? canExecute = null)` | Creates the command from an execute delegate and an optional guard. |
| `event EventHandler? CanExecuteChanged` | Raised by `RaiseCanExecuteChanged`. |
| `bool CanExecute(object? parameter)` | Invokes the guard; `true` when none was supplied. |
| `void Execute(object? parameter)` | Invokes the execute delegate. |
| `void RaiseCanExecuteChanged()` | Signals that `CanExecute` may have changed. |

| `RelayCommand<T>` member | Description |
|---|---|
| `RelayCommand(Action<T?> execute, Func<T?, bool>? canExecute = null)` | As above; delegates receive the command parameter. |
| `event EventHandler? CanExecuteChanged` | Raised by `RaiseCanExecuteChanged`. |
| `bool CanExecute(object? parameter)` | Casts the parameter to `T?` and invokes the guard; `true` when none was supplied. |
| `void Execute(object? parameter)` | Casts the parameter to `T?` and invokes the execute delegate. |
| `void RaiseCanExecuteChanged()` | Signals that `CanExecute` may have changed. |

## Routed commands

A `RoutedCommand` says what is wanted, not who does it: it runs the nearest `CommandBinding` for it, from a control outwards to the
form. One menu item *Copy* then serves whatever has the focus. Names, texts, keys and rules are WPF's.

```csharp
copyItem.Command = ApplicationCommands.Copy;                       // the text box with the focus copies its selection
saveItem.Command = ApplicationCommands.Save;                       // shows "Ctrl+S", which works too
form.GetCommandBindings().Add(new(ApplicationCommands.Save, (_, _) => Save(), (_, e) => e.CanExecute = isDirty));
form.GetInputBindings().Add(new(viewModel.Refresh, Keys.F5));      // any ICommand
list.GetInputBindings().Add(new(MouseButtons.Left, 2) { Command = viewModel.Open });
```

- **Where a command starts**: at the `CommandTarget`; else a button's at the button, and that of a menu, a tool bar or a key at the
  control with the focus. From there it goes outwards. A binding whose `CanExecute` says no hands it on.
- **Keys** go outwards from the focus too. On each control its input bindings come first, the last one added before the others, then the
  keys of the commands it has bindings for. A shortcut of a menu comes before all of them. A text box keeps the keys it edits with.
- **Text boxes** (`TextBox`, `RichTextBox`, `CodeTextBox`, an editable `ComboBox`) answer `Copy`, `Cut`, `Paste`, `Undo`, `Redo` and
  `SelectAll` without a binding. `Paste` can always run there: the clipboard is only read when somebody pastes.
- **Enabled** follows the answer. Routed commands are asked again each time the application is idle, and by `CommandRequery.Suggest()`
  after work that ends elsewhere. A view model's own command joins in by handing its `CanExecuteChanged` on to
  `CommandRequery.Suggested`, which keeps nobody alive.
- **Clicks** reach the input bindings of a control and of those around it, unless the control takes the focus by a click. A control
  drawn by the platform reports only what its backend reports.

| Member | Description |
|---|---|
| `RoutedCommand(string name, params Keys[] inputGestures)`, `RoutedUICommand(string text, string name, params Keys[] inputGestures)` | A command; the second has the text menus show. |
| `bool CanExecute(object? parameter, Control? target)`, `void Execute(object? parameter, Control? target)` | Asks or runs it from a control; `null` is the one with the focus. |
| `ApplicationCommands` | `Cut`, `Copy`, `Paste`, `Undo`, `Redo`, `Open`, `Save`, `Find`, `Help` and the rest of WPF's 23. |
| `control.GetCommandBindings()`, `control.GetInputBindings()` | The collections of a control; the first use makes them. |
| `CommandBinding(RoutedCommand command, ExecutedRoutedEventHandler? executed, CanExecuteRoutedEventHandler? canExecute)` | Who answers. Without `canExecute` it always can. |
| `InputBinding(ICommand? command, Keys keys)`, `InputBinding(MouseButtons button, int clicks, Keys modifiers)` | Keys or a click, with `Command`, `CommandParameter` and `CommandTarget`. |
| `CommandRequery.Suggested`, `CommandRequery.Suggest()` | When to ask again. |

## PropertyBinding&lt;T&gt;

The binding primitive: connects a source property on any `INotifyPropertyChanged` to an arbitrary
target, expressed entirely through delegates. The higher-level control data-binding layer is built
on it, and it serves MVVM, MVC and MVP alike.

```csharp
public PropertyBinding(
    INotifyPropertyChanged source,
    string sourcePropertyName,
    Func<T> getSource,
    Action<T> setTarget,
    BindingMode mode = BindingMode.OneWay,
    Action<T>? setSource = null,
    Func<T>? getTarget = null,
    Action<EventHandler>? subscribeTargetChanged = null,
    Action<EventHandler>? unsubscribeTargetChanged = null)
```

Semantics:

- The binding is **active immediately**: construction performs the initial synchronization —
  target→source for `OneWayToSource`, source→target for every other mode (for `OneTime` that single
  push is all that ever happens).
- `sourcePropertyName` (pass `nameof(...)`) only **filters** the source's `PropertyChanged` event;
  it never looks a member up. A notification with a null/empty property name counts as
  "everything changed" and refreshes the target.
- `TwoWay` and `OneWayToSource` **require** `setSource` and `getTarget` (an `ArgumentException`
  otherwise). Write-back is driven by the target's own change event, hooked through
  `subscribeTargetChanged`/`unsubscribeTargetChanged`; without those hooks the target is only read
  at construction.
- An internal guard suppresses re-entrancy, so a two-way binding cannot ping-pong.
- `Dispose()` detaches both endpoints and is idempotent.

**Lifetime:** the source object itself keeps the binding alive through its PropertyChanged subscription — keep the reference only if you want to dispose the binding early — it subscribes to the
source, not the other way round. Hold it in a field for as long as the view lives (as the demo's
`MainForm` does), and dispose it to disconnect early.

All four `BindingMode` values exist:

| Mode | Flow |
|---|---|
| `OneWay` | Source changes are pushed to the target; the target never writes back. |
| `TwoWay` | Changes flow both ways. |
| `OneWayToSource` | Target changes are written back to the source; the source never pushes. |
| `OneTime` | The source value is applied to the target once, at bind time, and never again. |

| Member | Description |
|---|---|
| `BindingMode Mode { get; }` | The flow direction chosen at construction. |
| `PropertyBinding(source, sourcePropertyName, getSource, setTarget, mode, setSource, getTarget, subscribeTargetChanged, unsubscribeTargetChanged)` | Creates and immediately activates the binding (full signature above). |
| `void Dispose()` | Detaches the binding from both endpoints. |

### Bind sugar, converters, fallbacks, validation

The fluent layer over the primitive lives in `BindingExtensions`: control-first `Bind` overloads so
a binding reads as one line at the call site —

```csharp
label.Bind(vm, nameof(vm.Count), v => v.Display, (c, text) => c.Text = text);
```

Three shapes exist: a plain value-setter overload, the canonical control-passing overload above,
and a full two-way overload taking `setSource`/`getTarget` plus the target change-event
subscribe/unsubscribe pair. All of them accept optional `BindingFallback<T>` arguments —
`defaultValue` replaces the value when reading the source *throws* (the null-link-in-a-chain case),
`nullReplacement` replaces a successfully read `null` — and an optional `onError` callback.
Lifetime matches the primitive: the source holds the binding alive; keep the return value only to
dispose early.

Type conversion is `PropertyBinding<TSource, TTarget>` — the reflection-free `IValueConverter`
equivalent: a `convert` delegate on the way out, `convertBack` for the write-back modes.

Validation is `INotifyDataErrorInfo`-shaped but delegate-simple: `ObservableObject.SetError(name,
error)` stores one error per property (null clears) and raises `ErrorsChanged`; a `Bind(...,
onError: text => label.Text = text ?? "")` callback receives the current error at bind time and on
every change.

Nested paths chain typed selectors instead of parsing `"a.b.c"`: `BindingPath.Chain(vm,
nameof(vm.Child), v => v.Child, nameof(Child.Name), c => c.Name, onChanged)` returns a
`ChainedBinding` that re-subscribes when the middle link is swapped and observes the leaf property.

**`DataContext` as the source root.** `Control.DataContext` is ambient, as in WinForms (.NET 7+):
set it once on a form or panel and every descendant without its own sees it. `BindDataContext`
binds against whatever the control's context is and re-binds when it changes — on the control, on
an ancestor, or because the control moved under another parent:

```csharp
form.DataContext = vm;
label.BindDataContext<Label, MainViewModel, string>(nameof(vm.Count), v => v.Display, (c, text) => c.Text = text);
box.BindDataContext<TextBox, MainViewModel>((c, v) => c.Bind(v, nameof(v.Name), …)); // any shape
```

`DataContextChanged` tells a control its context changed, for anything a binding does not cover.

### A path of any length — `BindPath`

`BindPath` binds along `Customer.City.Name` from the data context, which may come after the binding and change:

```csharp
box.BindPath<TextBox, Shop, string>("Customer.City.Name", [s => s.Customer, s => s.Customer.City], s => s.Customer.City.Name, (c, v) => c.Text = v,
    BindingMode.TwoWay, (s, v) => s.Customer.City.Name = v, c => c.Text, update: DataSourceUpdateMode.OnValidation, fallback: "none");
```

The owners are the objects between the source and the last name; each is read only where the one before it is there. Every one that
has `INotifyPropertyChanged` is followed, and a replaced one is forgotten. While the path leads nowhere the control has `fallback`.

- `update` says when an edit is written: `OnPropertyChanged` (by the control's event, `subscribe`), `OnValidation`, or `Never`, which
  leaves it to `UpdateSource()`. A value nobody edited is not written, so a formatted or rounded one does not change the source.
- An exception of the conversion or the setter keeps the source as it is and is in `PathBinding.Error`.
- `source` binds to an object instead of the data context, `subscribeSource` to one that tells its changes by an event, such as
  another control; `context` takes the data context of another control. The path `"."` is the source itself.
- A change on another thread reaches the control on its own, and the binding ends with the control.

`ListControl.SetDataSource(items, selectFirst: false)` sets a list without selecting its first item, and keeps the selected one
where the new list has it. A list follows single changes of an `ObservableCollection<T>`, and the selection stays on its item.

### The primitive, spelled out

A two-way binding, mirroring the binding tests — any target with a value and a change event fits
the write-back shape:

```csharp
using Hawkynt.NativeForms.ComponentModel;

public sealed class PersonViewModel : ObservableObject
{
    private string _name = string.Empty;

    public string Name
    {
        get => _name;
        set => this.SetProperty(ref _name, value);
    }
}

public sealed class NameEditor
{
    private string _value = string.Empty;

    public event EventHandler? ValueChanged;

    public string Value
    {
        get => _value;
        set
        {
            if (_value == value)
                return;

            _value = value;
            this.ValueChanged?.Invoke(this, EventArgs.Empty);
        }
    }
}

var vm = new PersonViewModel { Name = "Ada" };
var editor = new NameEditor();

var binding = new PropertyBinding<string>(
    vm,
    nameof(PersonViewModel.Name),
    () => vm.Name,
    v => editor.Value = v,
    BindingMode.TwoWay,
    setSource: v => vm.Name = v,
    getTarget: () => editor.Value,
    subscribeTargetChanged: h => editor.ValueChanged += h,
    unsubscribeTargetChanged: h => editor.ValueChanged -= h);

editor.Value = "Grace"; // written back: vm.Name is now "Grace"
vm.Name = "Linus";      // pushed out:   editor.Value is now "Linus"
```

## ObservableList&lt;T&gt;

The reflection-free replacement for `BindingList<T>`: an `IList<T>` that raises a granular
`ListChanged` after every structural change, so a bound control repaints only what changed instead
of rebuilding.

```csharp
var list = new ObservableList<string>(["a", "b"]);
list.ListChanged += (_, e) => Console.WriteLine($"{e.ChangeType} at {e.Index}");

list.Add("c");    // Added at 2
list[0] = "A";    // Replaced at 0
list.Move(2, 0);  // Moved from OldIndex 2 to Index 0
list.RemoveAt(1); // Removed at 1
list.Clear();     // Reset at -1
```

`Move(oldIndex, newIndex)` reports `ListChangeType.Moved` carrying both `OldIndex` and `Index`, so a
bound control can reorder in place. Consumers that should observe but not mutate take the list as
`IReadOnlyObservableList<T>` — an `IReadOnlyList<T>` that still exposes `ListChanged`.

Appending with **no listener allocates nothing** beyond the underlying array's growth: the
null-conditional event raise short-circuits before the `ListChangedEventArgs` is constructed. The
allocation-budget tests guard this.

List controls consume it directly. `ListBox` and `DataGridView` each own an
`ObservableList<object?> Items`, subscribe to its `ListChanged`, and clamp selection/scroll and
repaint per change; their `DataSource` setter is a one-way convenience that clears `Items` and
refills it from any `IEnumerable`. Cell/row content is mapped by reflection-free selector delegates
(`ListBox.DisplaySelector`, `DataGridViewColumn.ValueSelector`), never by member-name strings:

```csharp
using Hawkynt.NativeForms;
using Hawkynt.NativeForms.ComponentModel;

public sealed record Person(string Name, int Age);

var listBox = new ListBox
{
    Bounds = new(0, 0, 160, 200),
    DisplaySelector = static item => ((Person)item!).Name,
};
listBox.Items.AddRange([new Person("Alice", 30), new Person("Bob", 25)]);

var grid = new DataGridView { Bounds = new(0, 0, 320, 200) };
grid.Columns.Add(new DataGridViewColumn("Name", static row => ((Person)row!).Name) { Width = 160 });
grid.Columns.Add(new DataGridViewColumn("Age", static row => ((Person)row!).Age) { Width = 60 });

grid.Items.AddRange([new Person("Alice", 30), new Person("Bob", 25)]);
grid.Items.Add(new Person("Carol", 40));           // granular repaint: Added at index 2
grid.DataSource = new[] { new Person("Dan", 22) }; // replaces all rows
```

| `ObservableList<T>` member | Description |
|---|---|
| `ObservableList()` | Creates an empty list. |
| `ObservableList(IEnumerable<T> items)` | Creates a list pre-filled from a sequence. |
| `event EventHandler<ListChangedEventArgs>? ListChanged` | Raised after every structural change. |
| `int Count` / `bool IsReadOnly` | Element count; always writable. |
| `T this[int index]` | Setter raises `Replaced`. |
| `void Add(T item)` / `void Insert(int index, T item)` | Raise `Added` with the item's index. |
| `void AddRange(IEnumerable<T> items)` | Adds several items, one notification per item. |
| `bool Remove(T item)` / `void RemoveAt(int index)` | Raise `Removed` with the index. |
| `void Clear()` | Raises `Reset` with index −1. |
| `bool Contains(T item)` / `int IndexOf(T item)` / `void CopyTo(T[] array, int arrayIndex)` / `GetEnumerator()` | Plain list plumbing, no notifications. |

| `ListChangedEventArgs` member | Description |
|---|---|
| `ListChangedEventArgs(ListChangeType changeType, int index)` | Describes one change. |
| `ListChangeType ChangeType` | `Added`, `Removed`, `Replaced` or `Reset` (clear/bulk). |
| `int Index` | The affected index, or −1 for `Reset`. |

## Binding a list by member name — `[Bindable]`

Selectors are the primary surface here: `DisplaySelector`, `ValueSelector` and their siblings take a
lambda, so the compiler checks them and nothing is resolved at run time. Two cases a lambda cannot serve
are code ported from Windows Forms, where the member is a string, and configuration that genuinely
arrives as one. For those, `[Bindable]` has the generator emit a compile-time lookup:

```csharp
[Bindable]
internal partial class Person
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
}

combo.SetDataSource(people, displayMember: nameof(Person.Name), valueMember: nameof(Person.Id));
listBox.SetDataSource(people, nameof(Person.Name));
```

The generated `Person.GetMemberAccessor("Name")` is a `switch` returning a static lambda that reads the
property, so by the time anything runs it is an ordinary property read — no `PropertyInfo`, nothing for a
trimmer to miss, and the AOT publish stays clean. `SetDataSource` is generic over `T : IBindableMembers`,
which is how the lookup is reached without ever naming a `Type`.

| | |
|---|---|
| **In the lookup** | every public, readable, non-static, non-indexer property — including get-only computed ones |
| **Not in it** | fields, private or protected properties, static properties, indexers |
| **Matching** | exact and case-sensitive |
| **Listed** | `GetBindableMembers()` lists them in declaration order (the class's own first), each with its `[DisplayName]` and `[Browsable]`: what a `DataGridView` generates its columns from |
| **A name that is not there** | throws `ArgumentException` from `SetDataSource`, naming the member and the type |

That last row is the point of doing it at compile time. A reflection-based binder answers a typo with a
blank column and no explanation; here the mistake surfaces at the call that made it. Omit a member and the
corresponding selector is left alone, so this composes with the lambda surface rather than replacing it.

Without the generator the attribute is inert: the class still compiles and the selector surfaces still
work — only `SetDataSource`'s name overload is unavailable, because the interface is unimplemented. See
[PropertyGrid — getting the generator](controls/propertygrid.md#getting-the-generator).

## Windows Forms bindings — `DataBindings`

Code ported from Windows Forms binds a control property to a data member by name, and so can code here:

```csharp
nameBox.DataBindings.Add("Text", customers, "Name", true, DataSourceUpdateMode.OnPropertyChanged);
cityBox.DataBindings.Add("Text", customers, "Address.City");          // a nested path
priceBox.DataBindings.Add(new Binding("Text", order, "Price", true) { FormatString = "C2" });
```

`Binding` behaves as in Windows Forms: `Format`/`Parse`, `FormattingEnabled`, `FormatString`, `FormatInfo`,
`NullValue`, `DataSourceNullValue`, `ControlUpdateMode`, `DataSourceUpdateMode` (`OnValidation` writes back when
the control validates, `OnPropertyChanged` on every change, `Never` only through `WriteValue`) and
`BindingComplete`. A binding to a `BindingSource` or a list follows its current item; the controls of a form
share one `CurrencyManager` per data source through `BindingContext` (`Position`, `Current`, `PositionChanged`,
`EndCurrentEdit`, `CancelCurrentEdit`, `Refresh`), a plain object binds through a `PropertyManager`.

The names resolve without reflection. Each member comes from the item's `[Bindable]` lookup, which also writes
the member and follows its change — `INotifyPropertyChanged`, or a `NameChanged` event as Windows Forms'
convention has it; the control property from the toolkit's own table (`Text`, `Checked`, `Value`,
`SelectedValue`, …) or a `[Bindable]` control's lookup. ADO.NET data names its own members, so tables, relations and
columns need nothing more:

```csharp
nameBox.DataBindings.Add("Text", set, "Menu.Beverages");             // a table's current row
sizeBox.DataBindings.Add("Text", set, "Menu.MenuSizes.Size");        // a relation's rows, which follow it
form.BindingContext[set, "Menu"].Position++;                         // moves both
```

Where nothing knows a name, pass the members compiled:

```csharp
box.DataBindings.Add(new Binding("Text", invoice, "Total") {
    MemberPath = [BindableMember.Create<Invoice, decimal>("Total", static i => i.Total, static (i, v) => i.Total = v)],
});
```

The name-based `Add` takes them too (`memberPath:`, `propertyMember:`) and returns the binding. That is what the
WinForms importer writes when Roslyn knows the data source's item type — so a converted form
binds a `DataTable` column, or any class, with no lookup at run time — and where it does not, it marks the
project's classes on the path `[Bindable]` (and partial). A name that resolves nowhere throws
`ArgumentException` at the `Add` that named it.

Code that asks what a list holds gets Windows Forms' answers in its terms, still without reflection:
`ListBindingHelper` (`GetList`, `GetListName`, `GetListItemType`, `GetListItemProperties`), a currency's
`GetItemProperties()`, and a binding source's `GetItemProperties`, `GetListName`, `ApplySort` by
`PropertyDescriptor` (one or a `ListSortDescriptionCollection`), `SortProperty`, `SortDirection`,
`SortDescriptions` and `GetRelatedCurrencyManager` (`ICurrencyManagerProvider`). The descriptors come from a list
that describes itself (`ITypedList`, a `DataView`'s columns), else from the items' `[Bindable]` lookup, wrapping
its `BindableMember`s. Windows Forms describes an item *type*; here the items describe themselves, so an empty
list has no properties yet, and an item type is an array's element type, a generic list's type argument or the
first item's type.

Code that extends or watches the plumbing finds Windows Forms' hooks: a `BindingContext` subclass overrides
`AddCore`, `RemoveCore`, `ClearCore` and `OnCollectionChanged` (`Add`, `Remove`, `Clear` call them, and
`CollectionChanged` is raised, where Windows Forms throws on subscribing), `BindingContext.UpdateBinding` moves a
binding to another context's currency; a `BindingsCollection` (a control's or a currency's) runs `AddCore`,
`RemoveCore` and `ClearCore` between `CollectionChanging` and `CollectionChanged`; a project's own currency derives
from `BindingManagerBase` (`onCurrentChangedHandler` and `onPositionChangedHandler` back the events,
`UpdateIsBinding` is its to write); a `CurrencyManager` raises `ItemChanged`, `ListChanged` (in
System.ComponentModel's terms) and `MetaDataChanged` (`ResetBindings(true)`), and keeps `listposition` and
`finalType` for a derived class; a `BindingNavigator` holds its refresh back between `BeginInit` and `EndInit`,
and `OnRefreshItems()` runs `RefreshItemsCore` before the `RefreshItems` event.

A strip item is a bindable component too (`IBindableComponent`, as in Windows Forms):
`saveButton.DataBindings.Add("Enabled", document, "IsDirty")`. It binds `Text`, `Enabled`, `Visible`, `Tag`,
`BackColor`, `ForeColor`, `Image`, `ToolTipText`, `Checked`/`CheckState` (buttons and menu items),
`SelectedIndex`/`SelectedItem` (`ToolStripComboBox`) and `Value` (`ToolStripProgressBarItem`) by name, and follows
the `BindingContext` of its strip (a drop-down's items that of the owning item, a `ContextMenuStrip`'s items one of the menu's own, which can be set to the form's); as in Windows Forms it is never
validated, so `OnValidation` writes back only through `WriteValue`.

## Worked example

The demo's bound counter, self-contained: `CounterViewModel` from above plus the form that binds to
it. The button routes its click into the command; the one-way binding watches `Count` and pushes
the derived `Display` text onto the label.

```csharp
using System.Drawing;
using Hawkynt.NativeForms;
using Hawkynt.NativeForms.ComponentModel;

public sealed class CounterForm : Form
{
    private readonly CounterViewModel _viewModel = new();
    private readonly Label _label;
    private readonly Button _button;

    // Held in a field so the binding is not garbage-collected while the window lives.
    private readonly PropertyBinding<string> _labelBinding;

    public CounterForm()
    {
        this.Text = "Counter";
        this.Bounds = new(Point.Empty, new Size(320, 160));

        _label = new()
        {
            Bounds = new(20, 20, 280, 24),
            Text = _viewModel.Display,
        };

        _button = new()
        {
            Bounds = new(20, 64, 140, 36),
            Text = "Click me",
        };
        _button.Click += (_, _) => _viewModel.Increment.Execute(null);

        this.Controls.AddRange(_label, _button);

        _labelBinding = new(
            _viewModel,
            nameof(CounterViewModel.Count),
            () => _viewModel.Display,
            text => _label.Text = text);
    }
}
```

Run it like any NativeForms app — register the backends the build ships, then start the loop:

```csharp
using Hawkynt.NativeForms;
using Hawkynt.NativeForms.Backends;
using Hawkynt.NativeForms.Backends.Gtk;
using Hawkynt.NativeForms.Backends.Windows;

BackendRegistry.Register(new Win32Backend());
BackendRegistry.Register(new GtkBackend());

Application.Run(new CounterForm());
```

## Notes

**Lambdas everywhere.** Every binding/configuration surface — the `Bind` sugar, column
value/image/style selectors, read-only predicates, display-text/tooltip providers — accepts plain
`Func<>`/`Action<>` lambdas, never string member names and never `Expression<>` trees (interpreted
under NativeAOT). The WinForms string API (`DataBindings.Add("Text", vm, "Name")`) is there for ported
code, and resolves its names through `[Bindable]` or compiled members, never through reflection.

Planned, not yet implemented — tracked box-by-box in `docs/PRD.md` §3 and §6:

- **Source-generated property accessors** (`[Bindable]`) so `DataSource` + `DisplayMember` resolve
  member getters at compile time.
- **`IReadOnlyObservableList<T>`** and richer change granularity (move) for virtualized list
  controls.
- **Remaining list/selection binding:** `ListView` value binding; `ComboBox` already closes the
  `ValueMember`/`SelectedValue` loop reflection-free via its `ValueSelector` delegate, and
  `ListBox`/`DataGridView` `DataSource` + selectors are done (one-way).
- **An MVP passive-view sample** (`IView` interfaces + presenter).
