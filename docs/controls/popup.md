# Popup

> A floating surface for any `Control`, placed beside, below or above another control, at the pointer
> or at a screen coordinate — turning to the side with room at screen edges and closing on outside
> clicks or Escape when asked.

`Hawkynt.NativeForms.Popup` · strategy: **hosted control on `IPopupPeer` (`HostsControls = true`)** ·
component, no layout slot on its form

## Usage

```csharp
var content = new Panel { Size = new(180, 90) };
content.Controls.Add(new Button { Text = "Apply", Bounds = new(12, 12, 80, 28) });

var popup = new Popup {
  Child = content,
  PlacementTarget = searchBox,
  Placement = PopupPlacement.Bottom,
  StaysOpen = false,
  VerticalOffset = 4,
};
popup.IsOpen = true;
```

## API

### Properties

| Property | Type | Default | Description |
|---|---|---|---|
| `Child` | `Control?` | `null` | The control displayed inside the floating surface. Closing tears down its peer tree while keeping its managed state reusable for the next opening. |
| `DropShadow` | `bool` | `true` | Whether the platform draws a drop shadow under the floating surface where supported. |
| `HorizontalOffset` | `int` | `0` | Horizontal shift in pixels added to the placed screen position. |
| `IsOpen` | `bool` | `false` | Whether the popup is open. Setting `true` opens it (deferring until `PlacementTarget` or its form is realized if set early); setting `false` closes it. |
| `Name` | `string` | `""` | Component name used by designer code. |
| `Placement` | `PopupPlacement` | `PopupPlacement.Bottom` | Where the surface opens relative to `PlacementTarget`, the pointer, or the screen: `Bottom`, `Top`, `Left`, `Right`, `Center`, `Relative`, `RelativePoint`, `Mouse`, `MousePoint`, `Absolute`, `AbsolutePoint`. |
| `PlacementTarget` | `Control?` | `null` | The anchor control for target-relative placements (`Bottom`, `Top`, `Left`, `Right`, `Center`, `Relative`, `RelativePoint`) and the owner window source. |
| `StaysOpen` | `bool` | `true` | When `false`, clicks outside the popup and Escape close it (`IPopupPeer.LightDismiss = true`). When `true`, outside clicks pass through and only `IsOpen = false`, `Close()` or `Dispose()` closes it. |
| `Tag` | `object?` | `null` | Arbitrary caller data inherited from `Component`. |
| `VerticalOffset` | `int` | `0` | Vertical shift in pixels added to the placed screen position. |

### Methods

| Method | Description |
|---|---|
| `Show()` | Opens the popup (same as `IsOpen = true`). |
| `Close()` | Closes the popup (same as `IsOpen = false`). |
| `Dispose()` | Closes the popup, releases its native peer and detaches any pending target hooks. |

### Events

| Event | Description |
|---|---|
| `Opened` | Raised after the popup surface is shown. |
| `Closed` | Raised after the popup closes, whether through `Close()`, `IsOpen = false`, outside click or Escape. |

## Notes

- **Edge flipping.** For `Bottom`, `Top`, `Left` and `Right`, when the popup overflows the monitor's
  `Screen.WorkingArea` on the requested side and the opposite side offers more room, the popup turns
  to the opposite side. Along the perpendicular axis (and for pointer or absolute placements) the
  position clamps into `Screen.WorkingArea`.
- **Hosted controls.** Unlike `ToolStripDropDown`, clicking or typing inside `Child` never closes the
  popup under menu rules. The surface shares the toolkit's hosted-control popup surface so Tab,
  dialog keys, focus restoration and nested popups (such as a `ComboBox` inside `Child`) work across
  Win32, GTK 3, Cocoa and the headless test backend without deactivating the owning form.
- **Deferred opening.** Setting `IsOpen = true` before `PlacementTarget` is realized (such as inside
  `InitializeComponent()`) queues the opening until `PlacementTarget.HandleCreated` fires.
- **WPF import.** Imported from WPF `<Popup>` with `Child`, `IsOpen`, `Placement`, `PlacementTarget`,
  `StaysOpen`, `HorizontalOffset`, `VerticalOffset`, `Opened` and `Closed`. WPF-only members
  (`AllowsTransparency`, `PopupAnimation`, `PlacementRectangle`, `CustomPopupPlacementCallback` and
  `PlacementMode.Custom`) stay reported in the migration report.
