# Ruler

> An owner-drawn horizontal or vertical measuring ruler to place beside a scrollable, zoomable surface — a design surface, an image or a page. It labels the surface's coordinates in pixels, logical pixels, millimetres, centimetres, inches or points at the surface's zoom and scroll offset, marks the pointer and a selected span, and lets the user pull guides out of it.

`Hawkynt.NativeForms.Ruler` · strategy: **owner-drawn** · peer: `ICanvasPeer`

## Usage

```csharp
var top = new Ruler { Orientation = Orientation.Horizontal, Dock = DockStyle.Top, Height = 22 };
var left = new Ruler { Orientation = Orientation.Vertical, Dock = DockStyle.Left, Width = 22 };

// Follow the surface's zoom and scroll offset.
surface.ZoomChanged += (_, _) => top.Zoom = left.Zoom = surface.Zoom;
surface.Scrolled += (_, _) => { top.Origin = surface.ScrollX; left.Origin = surface.ScrollY; };

// Track the pointer and show the selected control's span.
surface.MouseMove += (_, e) => { top.Position = e.X / surface.Zoom + top.Origin; left.Position = e.Y / surface.Zoom + left.Origin; };
top.HighlightStart = selected.Left;
top.HighlightLength = selected.Width;

// Pull a vertical guide out of the top ruler onto the surface.
top.GuideDropped += (_, e) => {
  if (e.MarkerIndex < 0 && e.Location.Y > top.Height)
    top.Markers.Add(e.Position);
};
```

## API

### Properties

| Name | Type | Default | Description |
|---|---|---|---|
| `HighlightLength` | `double` | `0` | Length of the shaded selection band, in surface coordinates; `0` shades nothing. |
| `HighlightStart` | `double` | `0` | Where the shaded selection band starts, in surface coordinates. |
| `MajorStep` | `double` | — | The distance between labelled ticks, in `Units`: the smallest 1, 2 or 5 × 10ⁿ that keeps them at least 50 logical pixels apart and leaves room for the widest visible label. Read-only. |
| `Markers` | `RulerMarkerCollection` | empty | Guide positions, in surface coordinates, drawn as accent triangles. Every change repaints. |
| `Orientation` | `Orientation` | `Horizontal` | The axis the ruler measures. |
| `Origin` | `double` | `0` | The surface coordinate shown at the ruler's leading edge (the surface's scroll offset). With `Origin = 100` the label `100` sits at position 0. |
| `PixelsPerInch` | `double` | `96` | The surface's resolution, for physical units and logical pixels. |
| `Position` | `double` | `NaN` | The pointer's surface coordinate, drawn as a hairline; `NaN` draws none. |
| `Thickness` | `int` | 22 logical px | The ruler's natural thickness across its axis, in device pixels. Read-only. |
| `Units` | `RulerUnit` | `Pixel` | `Pixel`, `LogicalPixel` (pixels ÷ `PixelsPerInch`/96), `Millimeter`, `Centimeter`, `Inch` or `Point`. |
| `Zoom` | `double` | `1` | Device pixels per surface pixel. Must be positive. |

### Methods

| Name | Description |
|---|---|
| `RulerToSurface(double client)` | Maps a client position along the axis to a surface coordinate. |
| `SurfaceToRuler(double surface)` | Maps a surface coordinate to the client position along the axis. |

### Events

| Name | Description |
|---|---|
| `GuideDragStarted` | A left press on the ruler starts a guide drag: a new guide (`MarkerIndex` −1) or the marker under the pointer. |
| `GuideDragged` | Every pointer move of the drag. Dragging an existing marker moves it. |
| `GuideDropped` | The release. The ruler does not add a new guide itself: the host checks `Location` (in the ruler's client coordinates, possibly outside it) and adds to `Markers`. |

`RulerGuideEventArgs` carries `Position` (the surface coordinate along the axis), `Location` and `MarkerIndex`.

## Notes

- The mapping is `ruler position = (surface coordinate − Origin) × Zoom`, in device pixels from the leading edge. `Units` only changes the labels.
- Between labelled ticks the ruler draws minor ticks at a tenth, fifth or half of the step, whichever is the finest that stays at least 5 logical pixels apart.
- A vertical ruler stacks its label digits one per line, since `IGraphics` has no rotated text.
- Thickness, tick lengths and spacing are DPI-scaled; labels use the control's font and the theme's header colours. The selection band is a blend of the header and selection colours, the plain selection colour under high contrast.
- Under right-to-left layout a horizontal ruler counts from the right edge.
- A repaint allocates nothing once its labels are cached.
- [`ZoomPanel`](zoompanel.md) draws its rulers through `Ruler`, keeping its fixed 16-pixel look.

## Differences from WinForms

No equivalent.
