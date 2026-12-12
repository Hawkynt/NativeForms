# DockPanel / DockContent

> A Visual-Studio-style docking manager: a container that hosts movable, dockable panes around a

![DockPanel / DockContent in the NativeForms demo](../screenshots/06-docking.png)
> central document tab well. Panes dock to an edge, tab together, split apart with draggable splitters,
> tear off into floating windows, or collapse to auto-hide strips that fly out on hover. Dragging a
> pane caption raises docking overlay guides with a translucent landing preview; the whole arrangement
> round-trips through a compact save/load string.

`Hawkynt.NativeForms.DockPanel` · strategy: **owner-drawn** · peer: `ICanvasPeer`

## Usage

```csharp
var dock = new DockPanel { Bounds = new(0, 0, 900, 600), ImageList = icons };

// A central document well (open "files").
var editor = new DockContent("Program.cs") { Name = "doc.program", ImageIndex = _file };
editor.Controls.Add(new TextBox { Dock = DockStyle.Fill, Multiline = true });
dock.AddDocument(editor);

// Tool windows docked around the edges.
var solution = new DockContent("Solution Explorer") { Name = "tool.solution" };
solution.Controls.Add(new TreeView { Dock = DockStyle.Fill });
dock.Add(solution, DockState.Docked, DockEdge.Left);

dock.Add(new DockContent("Properties") { Name = "tool.props" }, DockState.Docked, DockEdge.Right);
dock.Add(new DockContent("Output")     { Name = "tool.out"   }, DockState.Docked, DockEdge.Bottom);

// A pane that collapses to an edge strip, and one that opens in its own window.
dock.Add(new DockContent("Toolbox") { Name = "tool.box" }, DockState.AutoHide, DockEdge.Left);
someContent.Float();

form.Controls.Add(dock);
```

Each `DockContent` is an ordinary container — its `Controls` hold real nested children that realize as
native peers — with a caption bar the manager paints (title, optional icon, close/float/auto-hide
buttons). The manager owns every caption, tab strip, splitter and edge strip, so the whole layout is
drawn and hit-tested in one place and a hidden or collapsed pane costs nothing.

## The state model

A pane's location is a `DockState`, with the clung-to edge carried separately by
`DockContent.DockEdge` (meaningful for `Docked` and `AutoHide`):

| `DockState` | Meaning |
|---|---|
| `Hidden` | Owned but shown nowhere — no caption, no tab, no strip. Its peer is vetoed, so it costs nothing. |
| `Docked` | Pinned to an edge, sharing a tab well with any siblings on the same edge, split from the rest by a draggable splitter. |
| `Document` | In the central document tab well — the editor area several documents share. |
| `Floating` | In its own top-level window, draggable and independent of the panel, owned by the panel's form so it stays above it. Closing the window hides the pane (its `CloseRequested` and `AllowClose` can keep the window open); `Show()` brings it back where it was docked before it floated. |
| `AutoHide` | Collapsed to a labelled strip on its edge; hovering or clicking the strip flies the pane out over the content, and it collapses again on an outside click or `Esc`. |

Assigning `DockContent.DockState` (or calling `Close`/`Float`/`ToggleAutoHide`/`Activate`) routes
through the owning `DockPanel`, which is the single writer of pane placement, so the layout tree,
z-order and persistence stay consistent. Only the panes actually on screen (docked or in the document
well) live in the manager's layout tree — a lazily built tree of splitter regions whose leaves are tab
groups; floating, auto-hidden and hidden panes live in side lists and cost the tree nothing.

## Drag docking — the overlay guides

Pressing a pane's caption (or one of its tabs) and dragging starts an in-place drag. The manager raises
a transient overlay surface — created only for the drag, torn down on drop, so nothing is allocated at
rest — that paints, over a light scrim:

- a **five-way guide diamond** centred on the region under the pointer (dock **left / top / right /
  bottom** of that region, or **centre** to add the pane as a new tab), plus four **panel-edge guides**
  for docking against the whole panel's outer edge; and
- a **translucent preview rectangle** of exactly where the pane will land.

Dropping performs the dock: a directional guide splits the target region (or the whole panel) and
inserts the pane with a fresh splitter; the centre guide tabs the pane into the target group. A pane
dragged out and dropped on a guide re-docks; pressing `Esc` cancels.

**Tear-off.** A caption or tab carried outside the panel, past every dock target, tears the pane off as
soon as the pointer leaves the panel. The pane floats in its own window with its caption under the
pointer, and the window follows the pointer for the rest of the same drag (#162). Carried back over the
panel, the drag shows the guides and preview as before, and releasing it there docks the pane. Released
outside, the window stays floating where it is. `Esc` during the drag puts the pane back on its edge or
in the document well (as a new tab there, not necessarily at its old position within the edge's split).
`Esc` reaches the panel only while it holds the keyboard; a platform that activates the new window
(Win32, or a window manager that focuses new windows) gives the keyboard to the float window. The panel
moves the window itself while it holds the pointer, so no backend hook is needed. This is runtime-tested
with real XTest input on GTK under X11. It is not runtime-tested on Win32 or macOS, and under a Wayland
compositor the window does not follow, because the compositor ignores a requested window position. A
pane with `AllowFloat` off is not torn off, and the drop does nothing.

**Docking a floating window back.** A floating window dragged by its own caption raises the same guides
while the pointer is over the panel, with the landing preview of the button under the pointer.
Releasing the window on a button docks the pane there. Released anywhere else, the window only moves, so
it can still float over the main window. Resizing a float window raises no guides. This follows the
window through `Form.ResizeBegin`/`LocationChanged`/`ResizeEnd`, which the Win32 backend reports and the
GTK backend infers on X11 from the window's moves while the pointer button is held (#162). The macOS
backend raises them from its window delegate and the mouse-up; that wiring compiles but has not been run
on a Mac. Under a Wayland compositor (which reports no window position) the drag is not followed, so a
floating pane docks back there by assigning `DockState` or calling `Show()` after closing its window.

Adjacent regions are separated by draggable splitters (the band shows the sizing cursor and resizes
live). `Ctrl+Tab` / `Ctrl+Shift+Tab` cycle the document well; the caption buttons close, float and
pin (auto-hide) the active pane.

## Persistence

`SaveLayout()` serialises the whole arrangement — the split tree, every pane's state/edge/active flag
and the floating windows' bounds — to a compact, reflection-free string;
`LoadLayout(layout, key => content)` restores it, resolving each pane by its key (`PersistId`, else
`Name`), and gives each docked pane the edge its group sits on. A key the resolver cannot map is skipped and a malformed token collapses to nothing, so an
older or partial layout still loads. A pane the panel owns that the layout does not place — it was
hidden when the layout was saved — is hidden after the load, and `Show()` returns it to its last place.

```csharp
var saved = dock.SaveLayout();          // "NFDOCK1|S(V,250,G(0,0,tool.solution),G(1,0,doc.program))|A(L:tool.box)|F()"
// … rearrange …
dock.LoadLayout(saved, key => panesByKey.GetValueOrDefault(key));
```

The format is `NFDOCK1|<tree>|<auto-hide>|<floating>`: the tree is a bracketed grammar of
`S(orient,ratio,child,child)` splits and `G(isDocument,active,key,…)` tab groups; the auto-hide section
is `A(edge:key,…)` and the floating section `F(key@x@y@w@h,…)`. Pane keys are percent-escaped so they
may hold any character.

## API

### `DockPanel`

| Member | Description |
|---|---|
| `ActiveContent` / `ActiveContentChanged` | The pane with the active caption. |
| `Add(content, state = Document, edge = Left)` | Adds a pane in the given state. |
| `AddDocument(content)` | Adds a pane to the central document well. |
| `Close(content)` | Closes a pane the way its close button does; returns `false` when `AllowClose` is off, a handler vetoed it, or the pane is not this panel's. |
| `ContentClosing` / `ContentClosed` | Raised around every close, whichever way it happens (tab ×, middle click, caption button, Ctrl+F4, `Close`, `DockContent.Close`). `ContentClosing` carries the `DockContent` and is cancellable, the place to ask "save changes?". The pane's own `CloseRequested` is asked first. |
| `Contents` | `IReadOnlyList<DockContent>` — every owned pane. |
| `DockToEdge(content, edge)` | Docks a pane to an edge, joining the tool group already there as a tab — also one a `LoadLayout` or a drag put there. Only an edge without a group gets a new region split off the whole layout. |
| `DockBeside(content, target, side)` / `DockAsTab(content, target)` | Docks a pane relative to another: splits the target's group and takes the region on `side`, or joins it as a tab (taking its document or docked state). The pane leaves wherever it was, a float window included; an unowned pane is adopted. Throws when the target is the pane itself, another panel's, or not on screen. |
| `DocumentTabStripEdge` | `TabAlignment` (default `Bottom`) — which edge each tab group's tab strip sits on. `Top`/`Bottom` lay the tabs in a horizontal row; `Left`/`Right` stack them in a vertical strip sized to the widest caption. |
| `ImageList` | The icons `DockContent.ImageIndex` (or `ImageKey`) index into. |
| `SaveLayout()` / `LoadLayout(string, Func<string,DockContent?>)` | Reflection-free layout round-trip. |
| `TabAt(Point)` / `TabBounds(content)` | The pane whose tab is at a client point, and a pane's tab rectangle (`null` when it has no tab: a lone pane in its group shows no strip). Hosts hit-test tabs through these instead of reproducing the geometry. |

### `DockContent`

| Member | Description |
|---|---|
| `AllowClose` / `AllowFloat` / `AllowAutoHide` | Which caption buttons the pane shows; `AllowClose` also gives its tab a × and lets a middle click close it. |
| `Close()` / `Float()` / `ToggleAutoHide()` / `Activate()` | State transitions (routed through the manager). |
| `Show()` | Shows a hidden pane where it was last docked — its edge group, the document well or its auto-hide strip, never a float window — or in the document well when it was never placed; activates a pane already on screen. |
| `CloseRequested` | Vetoable (`CancelEventArgs`) close pipeline. |
| `DockState` / `DockEdge` | Where the pane lives; assigning moves it. |
| `DockStateChanged` | Raised after the state changes. |
| `ImageIndex` | Icon index into `DockPanel.ImageList`, or `-1`. |
| `PersistId` | Stable key for save/load (defaults to `Name`). |
| `Title` | Caption text (an alias for `Text`). |

## Differences from WinForms

WinForms ships no docking manager — this mirrors the widely used *DockPanel Suite* rather than a
`System.Windows.Forms` type. The state model is deliberately split into `DockState` +
`DockEdge` (rather than DockPanel Suite's flattened enum).
Docked-pane *edges* are not stored in the layout string (the tree geometry is); `LoadLayout` derives
them from the tree instead — the group reached by walking toward an edge at every split along its axis
and toward the document well at every split across it is that edge's group — so `DockToEdge` after a
load joins it. A group split off an edge group (a Properties pane under the Outline) takes the side of
the document well it lies on, decided at the split that separates the two. Auto-hide edges are stored.

## Memory & paint

An empty `DockPanel` measures **≈544 B**, an empty `DockContent` **≈368 B** (both inside the 768 B
owner-drawn budget). A populated layout — several docked panes, a document tab well and two splitters —
repaints with **zero** managed allocation in steady state; the drag overlay allocates only while a drag
is in flight, and is disposed on drop.
