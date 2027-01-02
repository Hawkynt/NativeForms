# TreeView

> An owner-drawn tree painted in the native theme: hierarchical `TreeNode`s with expand/collapse

![TreeView in the NativeForms demo](../screenshots/03-lists.png)
> glyphs, connector lines, per-node icons from an `ImageList`, optional check boxes, single selection
> and a cancelable Before/After event pipeline — the expanded part of the tree is flattened into a
> row list and painting is virtualized to the visible window.

`Hawkynt.NativeForms.TreeView` · strategy: **owner-drawn** (native theme) · peer: `ICanvasPeer`

## Usage

```csharp
using Hawkynt.NativeForms;

var tree = new TreeView { Bounds = new(0, 0, 300, 220) }; // 10 rows at the default 22 px row height
var root = tree.Nodes.Add("Project");
root.Nodes.Add("src").Nodes.Add("Program.cs");
root.Nodes.Add("docs");
root.Expand();

tree.AfterSelect += (_, e) => Console.WriteLine(e.Node.Text);
tree.BeforeExpand += (_, e) => e.Cancel = e.Node.Tag is "locked"; // veto keeps it collapsed

tree.CheckBoxes = true;
tree.AfterCheck += (_, e) => Console.WriteLine($"{e.Node.Text}: {e.Node.Checked}");
```

Nodes are plain data: build, nest and expand them long before (or without) a backend existing —
attaching them to a realized tree just re-flattens and repaints.

## API

Inherits the common members of [`Control`](control.md).

### Properties

| Property | Type | Default | Description |
|---|---|---|---|
| `AllowReorder` | `bool` | `false` | Whether nodes can be dragged within the tree to reorder or reparent them, with a live insertion marker. Intra-tree movement, distinct from the cross-control `Control.AllowDrop` data drag. |
| `AutoExpandDelay` | `int` | `700` | Milliseconds the pointer must dwell on a collapsed node while dragging before it auto-expands; `0` disables hover-expansion. |
| `BorderStyle` | `BorderStyle` | `Fixed3D` | The frame: `Fixed3D` and `FixedSingle` draw the theme's field border, `None` draws none. |
| `CheckBoxes` | `bool` | `false` | Whether every node shows a themed check box (or, with a `StateImageList`, its images 0 and 1). |
| `DrawMode` | `TreeViewDrawMode` | `Normal` | Who paints the nodes: the tree, the `DrawNode` handler for each label (`OwnerDrawText`), or the handler for each whole row (`OwnerDrawAll`). |
| `FullRowSelect` | `bool` | `true` | Whether the selection highlight spans the row or only the label. A click anywhere on a row selects its node either way. |
| `HideSelection` | `bool` | `true` | Whether the selection is drawn only while the tree has focus. |
| `HotTracking` | `bool` | `false` | Whether the label under the pointer is drawn as a link: accent colour, underlined. |
| `ImageIndex` | `int` | `-1` | The icon of a node that sets none of its own; `-1` for none. |
| `ImageKey` | `string?` | `null` | The keyed alternative to `ImageIndex`. |
| `ImageList` | `ImageList?` | `null` | The icon store for `TreeNode.ImageIndex`; `null` for no icons. |
| `Indent` | `int` | `ItemHeight` | Pixels per level, also the width of the expand glyph's cell; negative values throw. |
| `ItemHeight` | `int` | theme row height | Pixel height of a row — also the indent per level while `Indent` is unset. |
| `LineColor` | `Color` | `Color.Empty` | The connector lines' colour; `Color.Empty` for the theme's faint line colour. |
| `Nodes` | `TreeNodeCollection` | empty | The root nodes. Mutating any level of the hierarchy re-flattens and repaints. |
| `PathSeparator` | `string` | `"\"` | The text between the labels of `TreeNode.FullPath`. |
| `RightToLeftLayout` | `bool` | `false` | With `RightToLeft` resolving to `Yes`, nodes indent from the right with their glyphs, check boxes and icons to the right of the text; the label editor follows. See [right-to-left layout](control.md#right-to-left). |
| `Scrollable` | `bool` | `true` | Whether the tree scrolls: with `false` the wheel does nothing and selecting a node off screen does not scroll to it. |
| `SelectedImageIndex` | `int` | `-1` | The icon of a selected node that sets no selected image of its own; `-1` keeps its normal image. |
| `SelectedImageKey` | `string?` | `null` | The keyed alternative to `SelectedImageIndex`. |
| `SelectedNode` | `TreeNode?` | `null` | The selected node. Setting it runs the vetoable `BeforeSelect`, scrolls the node into view and raises `AfterSelect`; setting `null` clears silently (no events); a node attached to a different tree throws `ArgumentException`. |
| `ShowDragImage` | `bool` | `true` | Whether a drag carries a translucent image of the dragged node (icon + label) under the pointer; `false` gives a marker-only drag. |
| `ShowNodeToolTips` | `bool` | `false` | Whether a node's `ToolTipText` pops up while the pointer rests on it — 500 ms to show, 5 s to auto-pop, hidden on leave, press, wheel or a move to another node (the `ToolTip` component's delays and look). |
| `ShowLines` | `bool` | `true` | Whether connector lines are drawn between nodes. |
| `ShowPlusMinus` | `bool` | `true` | Whether expand/collapse glyphs are drawn for parent nodes. |
| `Sorted` | `bool` | `false` | Keeps the nodes sorted, as in WinForms: turning it on sorts every level (by label in the current culture, or by `TreeViewNodeSorter`); while it is on, an added or inserted node goes to its sorted place, after the siblings it ties with, its own children sorted with it. A changed label stays put until `Sort()`. |
| `ShowRootLines` | `bool` | `true` | Whether root nodes get their own glyph/line cell. When `false`, everything shifts one indent level left and roots lose their glyphs. |
| `TreeViewNodeSorter` | `IComparer?` | `null` | The order of a sorted tree, given two `TreeNode`s. Setting one sorts the tree and turns `Sorted` on; setting `null` turns `Sorted` off and leaves the order as it is. |
| `StateImageList` | `ImageList?` | `null` | The images for `TreeNode.StateImageIndex`, drawn left of the icon; with `CheckBoxes` on, image 0 shows unchecked and image 1 checked instead of the check box. |
| `TopIndex` | `int` (get) | `0` | Index of the first visible row in the flattened tree (scroll position). |
| `TopNode` | `TreeNode?` | `null` | The node on the first shown row; setting a node of this tree expands its ancestors and scrolls it to the top, as far as the rows reach. |
| `VisibleNodeCount` | `int` (get) | `0` | The number of rows the expanded part of the tree currently occupies. |
| `VisibleCount` | `int` (get) | | How many whole rows the tree shows at once. |

### Events

| Event | Description |
|---|---|
| `AfterCheck` | Raised after a node's `Checked` state changed. |
| `AfterCollapse` | Raised after a node collapsed. |
| `AfterExpand` | Raised after a node expanded. |
| `AfterSelect` | Raised after `SelectedNode` changes to a node. |
| `BeforeCheck` | Raised before a node's `Checked` state flips; set `Cancel` to veto. |
| `BeforeCollapse` | Raised before a node collapses; set `Cancel` to veto. |
| `BeforeExpand` | Raised before a node expands; set `Cancel` to veto. |
| `BeforeSelect` | Raised before the selection moves to a node; set `TreeViewCancelEventArgs.Cancel` to veto. |
| `DrawNode` | Raised per painted node while `DrawMode` is an owner-draw mode; `DrawTreeNodeEventArgs` carries `Graphics` (`IGraphics`), `Node`, `Bounds` (the label's cell or the row), `State` (`TreeNodeStates`) and `DrawDefault`. |
| `ItemDrag` | Raised when a left or right press on a node travels past the drag threshold. `ItemDragEventArgs` carries the node in `Item` and the button in `Button`; raised with or without `AllowReorder`. |
| `NodeMouseClick` | Raised when a node's row is clicked with any button (glyph, check box, icon and label count), on the release over the same node. `TreeNodeMouseClickEventArgs` carries `Node`, `Button`, `Clicks`, `X`, `Y` and `Location`. |
| `NodeMouseDoubleClick` | Raised on the second press of a left double click on a node, before the node toggles. |
| `NodeMouseHover` | Raised once the pointer has rested on a node for 400 ms; again only after it moved to another node. |
| `NodeDragOver` | Raised continuously as the drop target changes during a drag; set `TreeNodeDragEventArgs.Cancel` to reject the current target (no marker, no drop). |
| `NodeDrop` | Raised when a dragged node is released over a valid target; set `Cancel` to abort the move. |
| `RightToLeftLayoutChanged` | Raised after `RightToLeftLayout` changed. |

The Before/After/expand/collapse/check args carry the affected node in `Node` and its cause in `Action`
(`TreeViewAction`: `ByMouse`, `ByKeyboard`, `Unknown` for code, `Expand`/`Collapse` for the expand events). The drag args
(`TreeNodeDragEventArgs`) carry `DraggedNode`, `TargetNode`, a `Location` of `Above` / `Onto` /
`Below`, and a `Cancel` flag.

### Methods

| Method | Description |
|---|---|
| `BeginUpdate()` / `EndUpdate()` | Bracket a batch of `Nodes` changes, as in WinForms. The rows re-flatten and repaint once at the next frame anyway, so the pair holds nothing back. |
| `CollapseAll()` | Collapses every node in the tree. |
| `ExpandAll()` | Expands every node in the tree. |
| `GetNodeCount(bool includeSubTrees)` | The number of root nodes, or of all nodes with `includeSubTrees`. |
| `HitTest(int x, int y)` / `HitTest(Point)` | A `TreeViewHitTestInfo` with the `Node` of the row at the point and the `Location` (`TreeViewHitTestLocations`, Win32's `TVHT_*` values): `PlusMinus`, `Indent`, `StateImage` (also the check box), `Image`, `Label`, `RightOfLabel`; `None` below the last row, `Above`/`Below`/`Left`/`RightOfClientArea` outside. |
| `Sort()` | Sorts every level and turns `Sorted` on. Nodes that compare equal end up in reverse order, as WinForms' sort leaves them. |

### TreeNode

Constructors: `TreeNode()`, `TreeNode(string text)`, `TreeNode(string text, TreeNode[] children)`,
`TreeNode(string text, int imageIndex, int selectedImageIndex)` and
`TreeNode(string text, int imageIndex, int selectedImageIndex, TreeNode[] children)`, as the WinForms designer
writes nested nodes; a child that already has a parent throws.

| Member | Type | Default | Description |
|---|---|---|---|
| `Bounds` | `Rectangle` (get) | empty | The node's label in client coordinates; empty while the node is not on a shown row. |
| `BackColor` | `Color` | `Color.Empty` | Fill behind the node's label (the label area, not the whole row); `Color.Empty` for none. A selected node shows the selection colours instead. |
| `Checked` | `bool` | `false` | The check state. Changing it raises `AfterCheck` on an attached control. |
| `ContextMenuStrip` | `ContextMenuStrip?` | `null` | The menu a right-click on the node's row opens instead of the tree's `ContextMenuStrip`. |
| `FirstNode` | `TreeNode?` (get) | `null` | The first child; `null` without children. |
| `ForeColor` | `Color` | `Color.Empty` | The label's text colour; `Color.Empty` uses the tree's `ForeColor`. A selected node shows the selection colours instead. |
| `FullPath` | `string` (get) | the label | The labels from the root down to the node, joined by the tree's `PathSeparator` (a backslash while detached). |
| `ImageIndex` | `int` | `-1` | The image-list index of the node's icon, or `-1` for the tree's `ImageIndex`. |
| `ImageKey` | `string?` | `null` | The image-list key of the node's icon — the string alternative to `ImageIndex` (index wins when both are set). |
| `Index` | `int` (get) | `0` | The node's position among its siblings; `0` for a node in no collection. |
| `IsEditing` | `bool` (get) | `false` | Whether the tree is renaming this node. |
| `IsExpanded` | `bool` (get) | `false` | Whether the node's children are currently shown. |
| `IsSelected` | `bool` (get) | `false` | Whether the node is its control's `SelectedNode`. |
| `IsVisible` | `bool` (get) | `false` | Whether the node is on a row the tree shows now: attached, every ancestor expanded, scrolled into view. |
| `LastNode` | `TreeNode?` (get) | `null` | The last child; `null` without children. |
| `Level` | `int` (get) | `0` | Zero-based depth: 0 for roots, parent level + 1 below. |
| `Name` | `string` | `""` | The node's key, as WinForms' `Name`: what the keyed `TreeNodeCollection` members look it up by, ignoring case. Never painted; `null` becomes `""`. |
| `NextNode` | `TreeNode?` (get) | `null` | The next sibling; `null` for the last one. |
| `NextVisibleNode` | `TreeNode?` (get) | `null` | The node shown after this one: an expanded node's first child, else the next sibling of the node or its nearest ancestor that has one. |
| `NodeFont` | `Font?` | `null` | The font of the node's label; `null` uses the tree's `Font`. The row keeps the tree's height. |
| `Nodes` | `TreeNodeCollection` (get) | empty | The child nodes, created on first access. |
| `Parent` | `TreeNode?` (get) | `null` | The parent node; `null` for roots. |
| `PrevNode` | `TreeNode?` (get) | `null` | The previous sibling; `null` for the first one. |
| `PrevVisibleNode` | `TreeNode?` (get) | `null` | The node shown before this one: the deepest shown descendant of the previous sibling, else the parent. |
| `SelectedImageIndex` | `int` | `-1` | The icon used while the node is selected, or `-1` for the tree's `SelectedImageIndex` (and then the normal image). |
| `SelectedImageKey` | `string?` | `null` | The keyed alternative to `SelectedImageIndex`. |
| `StateImageIndex` | `int` | `-1` | The node's image in the tree's `StateImageList`, or `-1` for none. |
| `StateImageKey` | `string?` | `null` | The keyed alternative to `StateImageIndex`. |
| `Tag` | `object?` | `null` | Arbitrary caller data. |
| `Text` | `string` | `""` | The node's label. |
| `ToolTipText` | `string` | `""` | The node's tip, shown while `ShowNodeToolTips` is on; empty shows none, `null` becomes `""`. |
| `TreeView` | `TreeView?` (get) | `null` | The tree this node is attached to; `null` while detached. |

| Method | Description |
|---|---|
| `BeginEdit()` | Starts renaming the node in its tree, as `TreeView.BeginEdit(node)`; a no-op outside a tree. |
| `Clone()` | A copy of the node and of all its children, copied in turn: label, key, images, colours, font, tip, menu, check state and the same `Tag`. The copy is in no collection and starts collapsed. The copy of a derived class is of that class: `CreateCloneInstance()` (protected virtual) copies its fields as they are, subscribers of its own events included, where WinForms runs the parameterless constructor; override it with `=> new MyClass()` for that. For a class without a public parameterless constructor WinForms' `Clone` throws a `MissingMethodException`; here it copies. An override of `Clone` returns `TreeNode`. |
| `Collapse()` | Hides the children (same pipeline). When the selected node vanishes under the collapsing one, the selection moves up to this node. |
| `EndEdit(bool cancel)` | Ends renaming the node, committing the text unless `cancel`; a no-op while it is not being renamed. |
| `EnsureVisible()` | Expands every ancestor and scrolls the attached control until this node is on screen. |
| `Expand()` | Shows the children. On an attached control this runs the cancelable Before/After pipeline; detached nodes just flip the state. |
| `ExpandAll()` | Expands the node and every descendant. |
| `GetNodeCount(bool includeSubTrees)` | The number of children, or of all descendants with `includeSubTrees`. |
| `Remove()` | Removes the node and its subtree from the collection it is in; a no-op for a node in no collection. |
| `SetChildLoader(Func<TreeNode, IEnumerable<TreeNode>>?)` | Registers a delegate that supplies the node's children the first time it is expanded — lazy population for large or **virtual** trees (folders, archive entries, remote listings). The node paints as expandable immediately; the loader runs once. `null` clears it. |
| `Toggle()` | Expands a collapsed node, collapses an expanded one. |

### TreeNodeCollection

An `IReadOnlyList<TreeNode>` with `Add(string)`, `Add(TreeNode)`, `AddRange`, `Insert`, `Remove`,
`RemoveAt`, `Clear`, `IndexOf`, `Contains`, `CopyTo`, `IsReadOnly` and a settable `this[int]` (the node
there leaves with its subtree). Adding a node that already lives in a collection throws — remove
it first. Every structural change re-parents the affected subtree and, if a control is attached,
re-flattens and repaints; removing the subtree holding the selected node clears the selection.

The keyed members work on `TreeNode.Name`, ignoring case, as in WinForms: `this[string]` (the first
match, or `null`), `IndexOfKey`, `ContainsKey`, `RemoveByKey` (an unknown key does nothing) and
`Find(key, searchAllChildren)`, which lists this collection's matches before it descends into each
child's subtree and throws for an empty key. `Add` and `Insert` take a key in front of the label, with
an image index (and selected image index) or an image key (and selected image key) behind it, and
return the new node.

## Notes

- **Default size.** A new tree view is 121×97, the Windows Forms `DefaultSize`.
- **Per-node colours and tips cost nothing until used.** `ForeColor`, `BackColor`, `ToolTipText` and the state image share one holder a node allocates on its first assignment, so a plain node carries a single null reference for all of them. The tree's WinForms-shaped options (`Indent`, `LineColor`, the default and state images, `HideSelection`, owner draw, the node mouse events, …) likewise live in one holder made on the first write. They are honoured by `TreeView`; `TreeListView` paints its rows itself and ignores them for now.
- **Keys.** `KeyDown`/`KeyPress`/`KeyUp` fire before the tree's own navigation (see [control.md](control.md)), so a handler can claim F2, Delete or F12 with `Handled`.

**Virtualization.** The expanded part of the tree is flattened into a visible-row list, lazily:
structural changes only mark it dirty and the next access rebuilds it. Painting walks only the rows
intersecting the client area, so 100 000 root nodes paint the same handful of text operations as
ten. The wheel scrolls three rows per notch.

**Mouse.** A click on the expand glyph toggles the node without selecting it; with `CheckBoxes` on,
a click on the check cell toggles `Checked` without selecting. Clicks elsewhere on a row select it
(raising `AfterSelect`), and a second click on the same node within 500 ms toggles its expansion
(raising `NodeMouseDoubleClick` first). A right press neither selects nor toggles. Every click on a
row, any button, raises `NodeMouseClick` on its release; a press that travels past 4 px raises
`ItemDrag` instead.

**Keyboard.** Down/Up/Home/End/PageDown/PageUp walk the visible rows. Right expands the selected
node, then a second Right enters its first child; Left collapses an expanded node, otherwise jumps
to the parent. `+`/`−` expand/collapse, `*` expands the whole subtree, Enter toggles, and Space
toggles the check when `CheckBoxes` is on (expansion otherwise). The model lives in a shared
`TreeNavigation` helper, so [`TreeListView`](treelistview.md) navigates identically.

**Letter search.** Typed characters less than a second apart form one text, and the first visible node starting with it is
selected, from the selected node on, wrapping and ignoring case; one character, or the same one repeated, goes to the next such
node. Spaces are left out, as in Windows Forms, so a text with one inside is not found past it.

**Icons.** With an `ImageList` set, a node with a valid `ImageIndex` paints its icon (sized to the
row height minus 4 px) between the check box and the text; `SelectedImageIndex` swaps it while the
node is selected. A node without an image of its own falls back to the tree's `ImageIndex` (and
`SelectedImageIndex` while selected); with neither set it paints no icon. A state image from
`StateImageList` sits between the check cell and the icon, and only nodes that have one get the cell.

**Owner draw.** `DrawMode = OwnerDrawText` keeps the lines, glyphs, check boxes and icons and hands
each label's cell to `DrawNode`; `OwnerDrawAll` hands it each whole row. A handler that sets
`DrawDefault` gets the tree's own painting for that node. The arguments object is reused for every node,
so an owner-drawn repaint allocates nothing; do not keep it.

**Lines and glyphs.** Connector lines are dotted (`DashStyle.Dot`) in the theme's disabled-text
color (or `LineColor`), like the platform tree's. The dots sit on one checkerboard (pixels whose x + y is even), so the
pieces drawn row by row join without two dots or two gaps meeting. Expand glyphs appear only on nodes
that actually have children.

**Drag reorder.** With `AllowReorder` on, pressing a node and dragging past a few pixels begins a
drag (`ItemDrag`). Which third of the row under the pointer it is in decides the drop: the top
quarter inserts the node as a sibling above the target, the bottom quarter below it, and the middle
half reparents it as a child. An above/below drop paints an indented insertion line with end ticks;
an onto drop outlines the whole target row. Unless `ShowDragImage` is off, a half-transparent image of
the dragged node (its icon and label) rides under the pointer as well. `NodeDragOver` can reject a target (the marker hides and
the drop is refused) and `NodeDrop` can veto the release; neither vetoing nor a drop into the node's
own subtree is ever allowed. Hovering an onto-target that is a collapsed parent for `AutoExpandDelay`
milliseconds auto-expands it. A completed drop selects the moved node and scrolls it into view.

**Not yet implemented** (per `docs/PRD.md` §7.4): multi-selection and a virtual-mode node API.

## Differences from System.Windows.Forms.TreeView

- **No `GetItemRenderStyles`**: the Win32 custom-draw hook is not there; set a node's `ForeColor`, `BackColor` and `NodeFont`, or draw it in `DrawNode`.
- **No `TreeNodeConverter`, `TreeViewImageIndexConverter` or `TreeViewImageKeyConverter`**: they serve the Visual Studio property grid and CodeDOM serializer; the NativeForms designer reads and writes nodes and image indexes itself, without `TypeDescriptor`.
- **`TreeViewAction` follows the gesture being handled**: an event raised while the tree handles a click (or a drop) says `ByMouse`, a key `ByKeyboard`, otherwise `Unknown`, and the expand and collapse events always `Expand` and `Collapse` — so a handler that selects another node from inside a mouse event sees `ByMouse` there too, where Win32 would report `Unknown`.
- **`SelectedNode = null` raises no event**, as in WinForms; the veto pipeline runs only when selecting an actual node.
- **With [`Application.ControlBehavior`](application.md#events-of-changes-made-in-code) = `WindowsForms`** selecting, expanding and collapsing raise nothing before the tree is shown; when it is, the expand events of the nodes left expanded and the select events of the selected node follow. Removing the selected node of a shown tree selects its next sibling, else the parent (the previous one among the roots), and a collapse moves the selection to the collapsed node without select events. Either way a tree without a selection stays so when it gets the focus, where WinForms selects the first node.
- `BeforeSelect`/`BeforeCheck` and `ExpandAll`/`CollapseAll` exist as in WinForms (node-level folding is `Expand`/`ExpandAll`/`Collapse`/`Toggle` on `TreeNode`; there is no `TreeNode.CollapseAll`).
- **`FullRowSelect` defaults to `true`** and only decides how far the highlight reaches: a click right of a label selects the node either way, and `ShowLines` does not switch it off as it does on Win32. The WinForms importer writes WinForms' default out where a form leaves it unset (#546).
- **`DrawTreeNodeEventArgs.Graphics` is the toolkit's `IGraphics`**, not a GDI+ `Graphics`; `Node`, `Bounds`, `State` and `DrawDefault` are the same.
- **`TreeNodeMouseClickEventArgs` is not a `MouseEventArgs`**: it carries the same `Node`, `Button`, `Clicks`, `X`, `Y`, `Delta` and `Location`.
- **`TreeNode.FullPath` on a detached node** returns the path with a backslash instead of throwing.
