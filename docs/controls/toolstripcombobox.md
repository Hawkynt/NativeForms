# ToolStripComboBox

> A tool strip item hosting the toolkit's `ComboBox` — the filter, zoom or mode picker of a toolbar,
> the counterpart of WinForms `ToolStripComboBox`.

![ToolStripComboBox in the NativeForms demo](../screenshots/20-toolbars.png)

`Hawkynt.NativeForms.ToolStripComboBox` · strategy: hosted [`ComboBox`](combobox.md) (owner-drawn in
the bar, see Notes) · base: `ToolStripControlHost` ([toolstrip.md](toolstrip.md))

## Usage

```csharp
var zoom = new ToolStripComboBox { DropDownStyle = ComboBoxStyle.DropDownList, HostWidth = 90 };
zoom.Items.AddRange(["100 %", "125 %", "150 %"]);
zoom.SelectedIndex = 0;
zoom.SelectedIndexChanged += (_, _) => view.Zoom = zoom.SelectedIndex;
strip.Items.Add(zoom);
```

## API

| Member | Type | Default | Description |
|---|---|---|---|
| `AutoCompleteMode` | `AutoCompleteMode` | `None` | How typing in the editable style completes against the items. |
| `ComboBox` | `ComboBox` (get) | | The hosted combo; every other member forwards to it. |
| `DropDownStyle` | `ComboBoxStyle` | `DropDownList` | Editable (`DropDown`) or closed (`DropDownList`) field. |
| `DroppedDown` | `bool` | `false` | Whether the list is open; settable. |
| `HostWidth` | `int` | `121` | The slot the bar reserves, inner padding included (WinForms' default width). |
| `Items` | `ObservableList<object?>` | empty | The list entries. |
| `MaxDropDownItems` | `int` | `8` | Rows the open list shows before it scrolls. |
| `PlaceholderText` | `string` | `""` | Greyed hint while nothing is selected or typed. |
| `SelectedIndex` | `int` | `-1` | The selected entry's index. |
| `SelectedItem` | `object?` | `null` | The selected entry. |
| `Text` | `string` | `""` | The field's text: typed text when editable, the selected entry's text when closed (assigning selects the entry with that text). |
| `SelectedIndexChanged`, `DropDown`, `DropDownClosed` | events | | Forwarded from the combo. |

The `ToolStripControlHost` members apply too: `Control`, `Focus()`, and the forwarded `TextChanged`,
`KeyDown`, `KeyUp`, `KeyPress`, `Enter`, `Leave`, `GotFocus` and `LostFocus` events, plus the item
model (`Enabled`, `Visible`, `ToolTipText`, `Tag`).

## Notes

- **Height.** A toolbar row is shorter than several desktops draw a native combo box, so the hosted
  combo stays on the owner-drawn painter (`UseNativeWidget = false`, set by `ToolStripControlHost`),
  which takes whatever height the bar hands it. Assign `ComboBox.UseNativeWidget = true` to opt back
  in.
- **Overflow.** When the bar is too narrow, the item moves into the overflow menu like any other
  item: the combo is hidden and the item is listed as a row showing the combo's text (the item
  caption mirrors it, with `&` shown as typed). With room again, the combo comes back in its slot.
- Testable headlessly: `ToolStripHostedItemTests` pin the forwarding, the selection event raised by
  a click in the open list, and the overflow round trip.

## Differences from System.Windows.Forms.ToolStripComboBox

- **`DropDownStyle` defaults to `DropDownList`**, like the toolkit's `ComboBox`; `Simple` is not
  supported.
- The overflow menu lists the item as a row with the combo's text rather than hosting the combo in
  the drop-down; picking the row raises the item's `Click`.
- No `Sorted`, `DropDownWidth`/`DropDownHeight`, `FlatStyle`, `MaxLength`, `IntegralHeight`,
  `AutoCompleteSource`/`AutoCompleteCustomSource`, `DropDownStyleChanged` or `TextUpdate`.
- `Text` hides the item caption (`ToolStripItem.Text`), as in WinForms; read through a
  `ToolStripItem` reference it returns the mirrored caption.
