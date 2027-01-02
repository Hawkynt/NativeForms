# ShapeBox

> A rectangle, an ellipse or any path, filled with a colour or a gradient and outlined with a pen. The counterpart of WPF's
> `Rectangle`, `Ellipse`, `Line`, `Polyline`, `Polygon` and `Path`.

`Hawkynt.NativeForms.ShapeBox` · strategy: **owner-drawn** · peer: `ICanvasPeer`

## Usage

```csharp
var dot = new ShapeBox { Kind = ShapeKind.Ellipse, Size = new(40, 40), FillColor = Color.Red, StrokeColor = Color.Black };

var check = new ShapeBox {
  Kind = ShapeKind.Path, Data = "M 2,9 L 7,14 L 16,3", Size = new(18, 18),
  StrokeColor = Color.SeaGreen, StrokeThickness = 3, StrokeCap = StrokeCap.Round, StrokeJoin = StrokeJoin.Round,
};

var banner = new ShapeBox {
  Dock = DockStyle.Top, Height = 48, CornerRadiusX = 8, CornerRadiusY = 8,
  Fill = new LinearGradientFill(new PointF(0, 0), new PointF(1, 0), new GradientStop(Color.Navy, 0), new GradientStop(Color.SkyBlue, 1)),
};
```

## API

### Properties

| Property | Type | Default | Description |
|---|---|---|---|
| `CornerRadiusX`, `CornerRadiusY` | `float` | `0` | The radii of a rectangle's corners; at most half a side. The corners are sharp while one of them is 0. |
| `DashPattern` | `float[]` | empty | The lengths of dashes and gaps in turn, in multiples of the line's thickness; empty for a solid line. An odd number of lengths is taken twice. |
| `Data` | `string` | `""` | The path of `ShapeKind.Path` in the mini-language of WPF and SVG: `M`, `L`, `H`, `V`, `C`, `S`, `Q`, `T`, `A`, `Z`, lower case for relative ones, `F0` (even-odd, the default) or `F1` (nonzero) before it. `ArgumentException` for a text that is no path. |
| `Fill` | `GradientFill?` | `null` | A `LinearGradientFill` or `RadialGradientFill`; it goes before `FillColor`. |
| `FillColor` | `Color` | empty | The colour inside; empty or transparent for none. |
| `Kind` | `ShapeKind` | `Rectangle` | `Rectangle`, `Ellipse` or `Path`. |
| `Origin` | `PointF` | `0, 0` | The point of the path at the upper-left corner of the control, while `Stretch` is `None`. |
| `Stretch` | `Stretch` | `None` | How a path fills the control: as it is written, stretched (`Fill`), or keeping its proportions (`Uniform`, centred; `UniformToFill`). A rectangle or an ellipse fills the control, and is a square or circle with the two uniform ones. |
| `StrokeCap` | `StrokeCap` | `Flat` | The ends of an open line: `Flat`, `Square`, `Round`, `Triangle`. Dashes end flat. |
| `StrokeColor` | `Color` | empty | The colour of the outline; empty or transparent for none. |
| `StrokeJoin` | `StrokeJoin` | `Miter` | The corners of the outline: `Miter`, `Bevel`, `Round`. A tip further out than five times the thickness is cut off. |
| `StrokeThickness` | `float` | `1` | The thickness of the outline in pixels; `ArgumentOutOfRangeException` below 0. |

Inherits the common members of [`Control`](control.md), plus the owner-drawn surface of
`OwnerDrawnControl` (`Invalidate`, `Focus`).

### Gradients

`LinearGradientFill(start, end, stops…)` runs from one point to the other, `RadialGradientFill(center, origin, radiusX, radiusY, stops…)` from
`origin` to an ellipse around `center`. All of them are parts of the shape: `(0, 0)` is its upper-left corner, `(1, 1)` its lower-right one.
A `GradientStop` has a colour and an offset from 0 to 1. `Spread` says what is beyond the ends: the last colour (`Pad`), the
gradient back and forth (`Reflect`) or again (`Repeat`).

## Notes

- **Outline.** That of a rectangle or an ellipse lies within the control, and so does that of a stretched path. Of a path as it is
  written, half the line is outside of its points, as in WPF; what is outside of the control is cut off.
- **Overlapping shapes.** A control hides what is behind it, but a `ShapeBox` draws the other shapes of the same container that lie under it,
  so shapes can overlap. Anything else behind it, such as a label, is hidden by its `BackColor`.
- **Sharpness.** Plain rectangles and ellipses are the platform's own. Everything else is drawn smoothly at the resolution of the
  screen, with coordinates between the pixels, also in a [`Viewbox`](viewbox.md).
- Nothing is allocated while it repaints.
- Runs on every backend from the same Core code (Win32, GTK 3, Cocoa).
