# UserControl

> The base of a reusable piece of UI designed like a form: a [`Panel`](panel.md) with its own `InitializeComponent` in a `.Designer.cs`, placed on forms like any control.

`Hawkynt.NativeForms.UserControl` · strategy: **owner-drawn** (a `Panel`) · peer: `ICanvasPeer`

## Usage

```csharp
// AddressBox.cs
public partial class AddressBox : UserControl
{
    public AddressBox() => InitializeComponent();

    public string? Caption { get; set; }
}

// MainForm.Designer.cs
this.shipping = new Acme.AddressBox();
this.shipping.Location = new Point(12, 12);
this.Controls.Add(this.shipping);
```

Create one with the designer's File > New (base `UserControl`) or
`dotnet new nativeforms-form -n AddressBox --base UserControl`. In the
[designer](../designer.md#user-controls) the project's user controls are in the toolbox group
Project, and other forms show them with their own design.

## API

Everything of [`Panel`](panel.md) — including the scroll members (`AutoScroll`, `AutoScrollMargin`, `AutoScrollMinSize`, `AutoScrollPosition`, `HorizontalScroll`/`VerticalScroll`, `Scroll`, `ScrollControlIntoView`), so a settings page designed as a user control scrolls like a WinForms one — and:

| Name | Type | Description |
|---|---|---|
| `AutoSize` / `AutoSizeMode` | `bool` / `AutoSizeMode` | Inherited from `Panel`: the user control fits its children plus its padding when it is placed on a form |
| `ClientSize` | `Size` | The size of the area its controls are laid out in, which a `.Designer.cs` sets as for a form. The same as `Size`, as for a `Form`. |
| `AutoValidate` | `AutoValidate` | Whether focus changes between its own controls validate them, as [`Form.AutoValidate`](form.md); `Inherit`, the initial value, reads back as the enclosing form's or user control's. See [control.md](control.md#validation). |
| `AutoValidateChanged` | event | Raised after `AutoValidate` was assigned a different value. |
| `ValidateChildren()` / `ValidateChildren(ValidationConstraints)` | method | Validates its controls in tab order, as [`Form.ValidateChildren`](form.md). |
| `Validate()` / `Validate(bool)` | method | Validates the focused control inside it and its containers up to this one, as [`Form.Validate`](form.md); `true` when the focus is elsewhere. |
| `CanFocus`, `TabStop` | `bool` | `true` for a user control with nothing inside that takes the focus, as in WinForms: one that paints itself and handles the keys gets them after Tab or a click. Otherwise the focus goes to the controls inside. |
| `ActiveControl` | `Control?` | The control inside it that has the focus, or had it last (WinForms' `ContainerControl.ActiveControl`); `null` before the focus entered it, and once that control is removed. Assigning moves the focus there while the focus is inside the user control (to the user control itself for `null`, when it can take the focus); otherwise it is remembered, and `Focus()` on the user control focuses it. A control outside it throws `ArgumentException`. Kept in a side table, so a user control the focus never enters costs nothing. |
| `ProcessTabKey(bool)` | protected virtual | Asked by Tab and Shift+Tab when the focus is inside: moves to the next (previous) control inside from `ActiveControl`, `false` past the last (first), so the form's walk goes on. |
| `UpdateDefaultButton()` | protected virtual | Called after every focus move to a control inside; the base does nothing (the form shows its default button itself). |
| `AutoScaleFactor` / `CurrentAutoScaleDimensions` | `SizeF` | Those of the form it is on, which scales the whole tree at once (`AutoScaleFactor` is protected, 1×1 off a form; `CurrentAutoScaleDimensions` empty off a form). |
| `Load` | `EventHandler` | Raised once, when the user control first gets its handle (shown on a realized form), from `OnCreateControl` after its base, as in WinForms. Override `OnLoad` in a subclass. |

`UserControl` itself is not in the designer's toolbox (`[DesignerBrowsable(false)]`); the types derived
from it are.

## Notes

- **Default size.** A new user control is 150×150, the Windows Forms `DefaultSize`, so one whose designer sets no `Size`/`ClientSize` still shows.
