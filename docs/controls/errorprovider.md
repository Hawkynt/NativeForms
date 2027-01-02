# ErrorProvider

> Marks controls that failed validation: an error icon beside the control, its message as the icon's
> tip and in the control's accessible description.

`Hawkynt.NativeForms.ErrorProvider` · strategy: **owner-drawn on every backend** (no platform has a
validation icon for an arbitrary widget) · component; one small owner-drawn icon surface per marked
control, placed in that control's parent, plus one shared `ToolTip` and one blink `Timer`

## Usage

```csharp
var errors = new ErrorProvider();
components.Add(errors);

email.TextChanged += (_, _) =>
  errors.SetError(email, email.Text.Contains('@') ? "" : "Enter an e-mail address.");

// Or as the user leaves the field, from Validating (control.md, Validation):
age.Validating += (_, e) => {
  e.Cancel = !int.TryParse(age.Text, out _);
  errors.SetError(age, e.Cancel ? "Enter a number." : "");
};

errors.SetIconAlignment(age, ErrorIconAlignment.MiddleLeft);
errors.SetIconPadding(age, 4);
errors.SetError(age, "Required");   // icon left of the field, 4 px away
errors.SetError(age, "");           // icon gone
errors.Clear();                     // every error and per-control setting gone
```

## API

| Member | Type | Default | Description |
|---|---|---|---|
| `BlinkRate` | `int` | `250` | Milliseconds per blink phase. `0` turns blinking off (`BlinkStyle` becomes `NeverBlink`); negative throws `ArgumentOutOfRangeException`. |
| `BlinkStyle` | `ErrorBlinkStyle` | `BlinkIfDifferentError` | `BlinkIfDifferentError` blinks when an error appears or its message changes; `AlwaysBlink` blinks for as long as the error stands; `NeverBlink` never blinks. Stays `NeverBlink` while `BlinkRate` is 0. |
| `Icon` | `IImage?` | `null` | The image shown beside a control in error, at its own size. `null` draws the standard icon: a 16 px red disc with a white exclamation mark, scaled with the control's DPI. The provider does not own the image. |
| `RightToLeft` | `bool` | `false` | For a right-to-left locale: every icon goes to the other side of its control (`MiddleRight` shows at the middle left, `TopLeft` at the top right, …). A shown icon moves at once. |
| `RightToLeftChanged` | event | | Raised after `RightToLeft` changed. |
| `OnRightToLeftChanged(EventArgs)` | protected virtual | | Raises `RightToLeftChanged`. |
| `SetError(Control control, string? value)` | method | | Sets the control's message. Non-empty shows the icon (and blinks per `BlinkStyle`); empty or `null` removes it. Works before the control is realized or even parented. |
| `GetError(Control control)` | method | | The control's message, or an empty string. |
| `SetIconAlignment(Control control, ErrorIconAlignment value)` / `GetIconAlignment` | method | `MiddleRight` | Where the icon sits: left or right of the control, level with its top, middle or bottom. A shown icon moves at once. |
| `SetIconPadding(Control control, int padding)` / `GetIconPadding` | method | `0` | The gap in pixels between the control and its icon. A shown icon moves at once. |
| `RightToLeft` | `bool` | `false` | Mirrors every icon alignment (`MiddleRight` sits left of the control, a left one right of it); shown icons move at once. `GetIconAlignment` still returns what was set. Raises `RightToLeftChanged`. |
| `Tag` | `object?` | `null` | Arbitrary caller data; the toolkit never reads it (every `Component` has it). |
| `Clear()` | method | | Removes every error, icon and per-control setting, and stops following the controls. |
| `ErrorProvider(Control parentControl)` | constructor | | Sets `ContainerControl`, as WinForms' `ErrorProvider(ContainerControl)`. |
| `ContainerControl` | `Control?` | `null` | The control (usually the form) whose `BindingContext` finds the currency of `DataSource` and `DataMember`. |
| `DataSource` / `DataMember` | `object?` / `string?` | `null` | The data whose current item's errors (`IDataErrorInfo`, or `ObservableObject` validation) show beside the controls bound to it: one message per control, several bindings joined by line breaks. They update when the position moves, the item changes, a binding joins the currency, or a binding completes with an error; an emptied list clears them. |
| `BindToDataAndErrors(object? dataSource, string? dataMember)` | method | | Sets both at once. |
| `UpdateBinding()` | method | | Reads the current item's errors again, for a source that changed them without telling. |
| `HasErrors` | `bool` | `false` | Whether any control shows an error. |
| `CanExtend(object? extendee)` | method | | Any control but a form. |
| `Dispose()` | method | | `Clear()`, then releases the tip and the blink timer. |

## Notes

- **Placement.** The icon lives in the control's parent, outside the control's bounds: right of it at
  `Right + padding`, or left of it at `Left - width - padding` (never past the parent's left edge);
  vertically level with the control's top, centre or bottom. A layout panel (`FlowLayoutPanel`,
  `TableLayoutPanel`) and the Anchor/Dock engine leave the icon alone, so it takes no slot or cell and
  does not shift the control's siblings. Tab never stops on it.
- **Following the control.** The icon moves and resizes with the control, hides and shows with it, and
  goes to the new parent when the control is moved to another container (or leaves when the control is
  removed). An error set on a control without a parent shows its icon once the control gets one.
- **Tip.** Hovering the icon shows the message through a `ToolTip`, with the tip's usual delays.
- **Blinking** follows the WinForms component: a new or changed error runs ten phases at `BlinkRate`
  (dark on odd phases, lit on even ones), so the icon blinks five times and ends lit. The same message
  set again does not blink, unless `BlinkStyle` is `AlwaysBlink`, which restarts the phases and keeps
  cycling until the error is cleared. A provider set up before its form is shown starts blinking when
  the form is.
- **Accessibility.** The message is published with the control's own description: a control with
  `AccessibleDescription = "Your e-mail address."` and the error "Required" is described as
  "Your e-mail address. Required", and clearing the error restores the plain description. The icon
  itself is a `Graphic` element named by the message.
- **Backends.** The icon is an owner-drawn canvas, so Win32, GTK 3 and Cocoa draw it the same way, in
  the theme's error red. `ErrorProviderTests` pin placement, following, layout exemption, blinking, the
  tip, accessibility, `Clear` and `Dispose` headlessly.
- **Import.** The WinForms importer maps `ErrorProvider` to this component, including `SetError`,
  `SetIconAlignment` and `SetIconPadding` calls in `InitializeComponent`; see
  [winforms-import.md](../winforms-import.md).

## Differences from System.Windows.Forms.ErrorProvider

- **`ContainerControl` is a `Control`**, not a `ContainerControl`; it only finds the data source's currency, and the
  icon always goes into the marked control's own parent.
- **Data source errors** come from `IDataErrorInfo` or from the toolkit's `ObservableObject` validation. A binding
  added to the currency later rereads them, as WinForms' `CollectionChanged` does.
- `RightToLeft` mirrors only the icon placement, not the tip's reading order.
- **`Icon` is an `IImage`**, not a `System.Drawing.Icon`.
- **The provider holds a strong reference to every control it has an error or a setting for** until
  `Clear()` runs or the provider is disposed — dispose it with the form it serves.
- **A form cannot be marked**: an icon needs a parent to sit in.
