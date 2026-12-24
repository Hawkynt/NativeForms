# MdiClient

> The workspace of an MDI container: child forms with owner-drawn captions and frames that move, resize,
> minimize, maximize, close and arrange — the same on Win32, GTK and Cocoa.

![MDI child forms tiled in a workspace](../screenshots/33-mdi.png)

## Usage

`Form.IsMdiContainer = true` creates one and docks it into the form; child forms join through
`Form.MdiParent` (see [form.md](form.md#mdi-container-and-child-forms)). A workspace can also stand on its own
— on a tab page, in a panel — and host the forms added to it:

```csharp
var workspace = new MdiClient { Dock = DockStyle.Fill };
page.Controls.Add(workspace);
workspace.Controls.Add(new Form { Text = "Notes", ClientSize = new(280, 160) });
workspace.Controls.Add(new Form { Text = "Report", ClientSize = new(280, 160) });
workspace.LayoutMdi(MdiLayout.TileVertical);
```

A form added to a workspace keeps its `ClientSize` and gets a frame around it; a visible one opens and becomes
active at once. Without a container form around the workspace there is no menu bar to merge into or to carry a
maximized child's buttons, so a maximized child keeps its caption, and `MdiParent` is `null`.

## API

Everything from [`Control`](control.md), plus:

| Member | Type | Description |
| --- | --- | --- |
| `MdiChildren` | `Form[]` | The child forms in the order they joined. |
| `LayoutMdi(MdiLayout)` | method | `Cascade` overlaps the restored children back to front, each a caption lower and to the right; `TileVertical` puts them side by side and `TileHorizontal` stacks them (up to three in one line, a near-square grid beyond); `ArrangeIcons` lines the minimized ones up along the bottom (or top) edge. A maximized child is restored first; the tiles leave the row of minimized children free. |

The workspace is the classic application-workspace grey, mixed from the theme's control background and text
colours; an explicit `BackColor` replaces it.

## Behaviour

- **Frame.** A sizable child has a 4 px frame and a 22 px caption with its title and the close, maximize (or
  restore) and minimize buttons its `MinimizeBox`/`MaximizeBox` allow. The active child's caption is in the theme's
  accent colour. `FormBorderStyle.None` drops the frame; a fixed style keeps it but does not resize.
- **Mouse.** A press anywhere on a child activates it. The caption drags it, a double click on the caption
  maximizes or restores it, the edges and corners resize it (with the matching cursors), within its `MinimumSize`
  and `MaximumSize`.
- **Keyboard.** Ctrl+F6 / Ctrl+Tab activate the next child, Ctrl+Shift+F6 / Ctrl+Shift+Tab the previous one,
  Ctrl+F4 closes the active one. When the active child has nothing to focus, the workspace takes the keyboard, so
  no inactive child keeps typing. Tab never walks from the container into a child.
- **Stacking.** Activation brings the child to the front natively (`IContainerPeer.BringChildToFront`:
  `SetWindowPos` on Win32, the GDK window raise on GTK, re-adding the subview on Cocoa).
