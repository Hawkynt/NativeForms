# Viewbox

> A [`Panel`](panel.md) that lays its child out at the size it wants and scales it to fit its own
> bounds, centred, with inverse pointer hit-testing.

`Hawkynt.NativeForms.Viewbox` · strategy: **owner-drawn** · peer: `ICanvasPeer`

## Usage

```csharp
var box = new Viewbox {
  Bounds = new(0, 0, 300, 300),
  Stretch = Stretch.Uniform,
  StretchDirection = StretchDirection.Both,
};
box.Controls.Add(new Button { Text = "Go", Size = new(100, 50) });
form.Controls.Add(box);
```

## API

### Properties

| Property | Type | Default | Description |
|---|---|---|---|
| `Stretch` | `Stretch` | `Uniform` | How the child scales to fit `DisplayRectangle`: `Uniform` (keep aspect ratio, fit inside), `UniformToFill` (keep aspect ratio, fill and clip overflow), `Fill` (stretch each axis independently), or `None` (unscaled). |
| `StretchDirection` | `StretchDirection` | `Both` | Whether the child may grow, shrink or both: `Both` (any scale), `UpOnly` (never below 1×), or `DownOnly` (never above 1×). |

`Stretch` (enum): `None`, `Fill`, `Uniform`, `UniformToFill`.

`StretchDirection` (enum): `UpOnly`, `DownOnly`, `Both`.

Inherits [`Panel`](panel.md) (`BorderStyle`, `AutoSize`, `AutoSizeMode`, `Padding`) and through it the common members of [`Control`](control.md).

## Notes

- **Child sizing.** The first visible child in `Controls` is kept at its desired size (`GetPreferredSize(Size.Empty)` when `AutoSize` is on, otherwise its own `Size`). Its logical `Bounds` are not stretched; the `Viewbox` draws it scaled and centred inside `DisplayRectangle` and clips overflow to it.
- **Painted vs native children.** Owner-drawn controls (and controls that can render owner-drawn, such as `Button`, `Label`, `CheckBox` and `RadioButton`, when `UseNativeWidget` is unset) paint scaled onto the `Viewbox` surface without an unscaled child peer on top. Native-only controls (`TextBox`, `RichTextBox`, `WebView`) and controls with `UseNativeWidget = true` keep their native peer, positioned at the scaled, centred rectangle with a proportionally scaled font.
- **Input routing.** Pointer events (`MouseDown`, `MouseUp`, `MouseMove`, `MouseLeave`, `MouseWheel`, clicks and press capture) map through the inverse transform to the hit owner-drawn descendant in its own unscaled coordinates. Clicks in empty letterbox margins hit the `Viewbox`, not the child.
