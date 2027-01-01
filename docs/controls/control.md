# Control

> The abstract base of every visual element: WinForms-shaped geometry, `Text`, `Visible`/`Enabled`, ambient `Font`/colors/`Cursor`, `Anchor`/`Dock` layout, tab order and focus events, drag-and-drop, and a re-parenting `Controls` collection — all buffered until the form is shown, then live against the native peer.

![Control in the NativeForms demo](../screenshots/01-basics.png)

`Hawkynt.NativeForms.Control` · strategy: **base class** (subclasses wrap a native widget or owner-draw) · peer: `IControlPeer`

## Usage

```csharp
using Hawkynt.NativeForms;

var form = new Form { Text = "Demo", Bounds = new(0, 0, 320, 160) };
var button = new Button { Text = "OK", Bounds = new(20, 20, 140, 36), Enabled = false };
button.Click += (_, _) => button.Text = "Clicked";
form.Controls.Add(button);

button.Enabled = true;   // still buffered — no native widget exists yet

Application.Run(form);   // realizes the tree, flushes buffered state, shows the window
```

## Realization lifecycle

Set properties whenever you like — order does not matter. Before the form is shown, a control is pure managed state (a few fields, no native handle). When `Application.Run` starts, each control is *realized*: the backend creates its peer and the buffered state is flushed into the native widget (`Bounds`, `Text`, `Enabled`, `Visible`, then any explicitly set appearance). From then on, every property write forwards to the widget immediately, and native events (a button click, a window close) surface as the familiar .NET events. Setting a property to its current value is a no-op: no peer call, no event.

Realization walks the **whole tree** depth-first: any control can parent children (the window peer and every owner-drawn canvas are container peers), so nesting under `Panel`/`GroupBox`/`TabPage` just works. The tree stays live afterwards:

- `Controls.Add` on a realized container realizes the added control **and its subtree** immediately.
- `Controls.Remove`/`Clear` dispose the removed control's peer tree, children first. Its managed state (text, bounds, children) survives, so the control is back to its unrealized shape and re-realizes from the buffer when re-added.
- `HandleCreated` marks the end of a control's realization (after its children's), `HandleDestroyed` the start of its teardown (while `Handle` is still valid). Both fire again when a control re-creates its peer — e.g. a `Button` whose `FlatStyle` moves it off the native widget.
- A child's peer rectangle is the container's mapping of its logical `Bounds` (identity by default; an auto-scrolling `Panel` or `Form` trims it to its viewport, so a native widget never covers a scroll bar).

## API

### Geometry and identity

| Property | Type | Default | Description |
|---|---|---|---|
| `Bounds` | `Rectangle` | `(0, 0)` + `DefaultSize` | Position and size relative to the parent's client area, in pixels |
| `DefaultSize` (protected virtual) | `Size` | `Size.Empty` | The size a new control starts at, read once from the constructor (Windows Forms semantics): every control with a WinForms counterpart has that counterpart's (`Button` 75×23, `Label` 100×23, `Panel` 200×100, `UserControl` 150×150, `VScrollBar` 17×80, …; each control's page lists its own); a toolkit-only control without one starts empty. Override with a constant. |
| `ContextMenuStrip` | `ContextMenuStrip?` | `null` | The context menu a right-click opens at the cursor. Wired through the owner-drawn mouse pipeline; native-widget controls need right-click peer events first (tracked in [../PRD.md](../PRD.md)) |
| `Controls` | `ControlCollection` | empty | The child controls hosted by this control (allocated on first access) |
| `Enabled` | `bool` | `true` | **Effective** the same way: `false` inside a disabled ancestor; the setter writes only the local flag |
| `Location` / `Size` / `Left` / `Top` / `Width` / `Height` | — | from `DefaultSize` | Views over the single `Bounds` field. Every write, like `SetBounds(x, y, width, height[, BoundsSpecified])` (the parts not specified keep their values) and a layout engine placing the control, ends in `protected virtual SetBoundsCore(x, y, width, height, BoundsSpecified)`, so an override can constrain the bounds; a native window's own move or resize does not pass through it |
| `Right` / `Bottom` | `int` | — | The far edges, `Left + Width` and `Top + Height`; read-only |
| `Name` | `string` | `""` | Programmatic name — designer-style lookup data, never rendered. `null` resets to `""` |
| `Parent` | `Control?` | `null` | The containing control; `null` for a top-level form. Set by `Controls.Add`/`Remove`; assigning it moves the control as WinForms does (out of its parent's `Controls`, into the new one's, with the same events and realization; `null` removes it). A control has one parent: `Controls.Add` of a control another parent holds moves it, and adding a child again moves it to the end of `Controls` (the top of the z-order); assigning the same parent changes nothing |
| `Tag` | `object?` | `null` | Arbitrary caller-owned data; the toolkit never reads it |
| `Text` | `string` | `""` | Caption text: button label, form title, label text. `null` is normalized to `""` |
| `Visible` | `bool` | `true` | **Effective**, like WinForms: the getter reports `false` inside a hidden ancestor even while this control's own flag is set; the setter writes only the local flag |

### Layout

| Property | Type | Default | Description |
|---|---|---|---|
| `Anchor` | `AnchorStyles` | `Top \| Left` | Container edges the control is bound to: anchored edges keep their distance to the parent's `DisplayRectangle`, opposing anchors stretch, `None` drifts by half the delta. Assigning resets `Dock` to `None` — last one assigned wins, like WinForms |
| `ClientRectangle` | `Rectangle` | — | The client area at the origin: the control's size, a form's `ClientSize` |
| `ClientSize` | `Size` | — | The client area's size (`ClientRectangle.Size`), settable: the control gets the size that gives its client area that size, its location stays. On a control the client area is its whole size; a `Form` (an MDI child leaves out its frame) and a `UserControl` have their own. Computed, so every backend honours it |
| `DisplayRectangle` | `Rectangle` | — | The client rectangle available to content: the client area deflated by `Padding` (containers with chrome, like `GroupBox`, deflate further) |
| `Dock` | `DockStyle` | `None` | The parent edge the control glues itself to. Assigning resets `Anchor` to its default. Docked siblings claim edges in **reverse `Controls` order** — the last-added child docks first, so designer-style `Add(fill); Add(toolbar); Add(menu)` stacks the menu topmost, and `Fill` takes the remainder. Hiding a docked control releases its space until it is shown again. |
| `AutoScrollOffset` | `Point` | `(0, 0)` | Added to the position a scrolling container (`Panel`, `Form`) scrolls to when it brings this control into view — by focus or `ScrollControlIntoView`. Kept in the lazily allocated slots, so it costs an unset control nothing |
| `IsSharedSizeScope` | `bool` | `false` | Bounds a shared-size scope for [`TableLayoutStyle.SharedSizeGroup`](tablelayoutpanel.md#styles) tracks of itself and its descendants; stored in a flag bit, so an unset control pays nothing |
| `MaximumSize` | `Size` | `Empty` | The largest size the control sizes itself to; a zero component leaves that axis unbounded, a negative one throws `ArgumentOutOfRangeException`. Caps auto-size results — an auto-sized `Label` word-wraps at its width. On a `Form` it is also the user's resize limit. Kept in the lazily allocated appearance slots, so it costs an unset control nothing |
| `MaximumSize` | `Size` | `Empty` | The largest size the control takes; a zero component leaves that axis unbounded, a negative one throws `ArgumentOutOfRangeException`. Every bounds write is capped by it (a layout pass, an auto-size result, an assignment), and assigning it shrinks a larger control at once. An auto-sized `Label` word-wraps at its width. On a `Form` it is also the user's resize limit. Kept in the lazily allocated appearance slots, so it costs an unset control nothing |
| `MinimumSize` | `Size` | `Empty` | The smallest size the control takes; a zero component sets no floor on that axis, a negative one throws. Every bounds write is raised to it, after `MaximumSize` capped it, so the minimum wins where the two cross (the Windows Forms order). Assigning it grows a smaller control at once; that is not a size given, so a container still at its `DefaultSize` takes its anchor baseline from the size it gets next. On a `Form` it is also the user's resize limit. Same lazy slots as `MaximumSize` |
| `AutoSize` | `bool` | `false` | Whether the control resizes itself to its preferred size (Windows Forms semantics). The container applies it in its layout pass: an anchored child grows towards the edges it is not anchored to (anchored Right only, it grows leftwards; Bottom only, upwards), a child docked Top/Bottom takes its preferred height, Left/Right its preferred width. A `Form` applies it to itself; an unparented control waits for its container. Hidden from the designer on `Control`, offered by the controls that size themselves. Stored in a flag bit; `AutoSizeChanged` reports a change |
| `GetAutoSizeMode()` / `SetAutoSizeMode(AutoSizeMode)` (protected) | `AutoSizeMode` | `GrowOnly` | How far an auto-sized control follows its content: `GrowOnly` never shrinks below its current size, `GrowAndShrink` fits exactly. The public `AutoSizeMode` of `Panel`, `GroupBox`, `Form` and `Button` is built on it. A flag bit, no field |
| `Margin` | `Padding` | all zero | Spacing layout containers (`FlowLayoutPanel`, `TableLayoutPanel`) keep around this control; plain containers position by `Bounds` alone and count only the right and bottom margins when they auto-size. In a container with `ChildSpacing = ContainerSpacing.WindowsForms`, or a `TableLayoutPanel` with `CellLayout.WindowsForms`, a control whose `Margin` was never assigned has, and reads, the one it starts with in Windows Forms: 3 on every side, labels 3 left and right, `MonthCalendar` 9, strips and scroll bars none |
| `Padding` | `Padding` | all zero | Interior spacing between the control's edges and its content; honored through `DisplayRectangle`. Not ambient — each control owns its padding |
| `RightToLeft` | `RightToLeft` | `Inherit` | Text direction, resolved up the parent chain (default `No`). Text reads right to left and owner-drawn controls put their glyphs on the right; the layout itself mirrors only under `RightToLeftLayout` (see [Right to left](#right-to-left)) |

`SuspendLayout()`/`ResumeLayout()`/`ResumeLayout(bool)` coalesce bulk changes into one pass (calls nest); `PerformLayout()` runs the container's layout pass immediately. `LayoutEngine` is the engine that pass runs: every container reports its built-in one; a subclass overrides it with its own `LayoutEngine` (`Layout(container, args)` arranges the children, `true` lays the parent out again; `InitLayout(child, specified)` hears each join through the protected `InitLayout()`). `GetPreferredSize(Size proposed)` answers the size the control would like at a proposed size (a zero component proposes no limit): the proposal is fitted into `MinimumSize`/`MaximumSize`, the answer is fitted again, and `PreferredSize` is the answer for no proposal. The base returns the current `Size`; containers return their children's extent plus their chrome, measured controls their content. A control whose height follows its width — an auto-sized, wrapping `Label` — is measured at the width a Top/Bottom dock or a Left+Right anchor gives it within the same layout pass, so the docked siblings below it start under its last line.

### Focus and keyboard

| Member | Type | Default | Description |
|---|---|---|---|
| `CanFocus` | `bool` | — | Whether `Focus()` would succeed now: focusable kind, visible, enabled, realized |
| `CausesValidation` | `bool` | `true` | Whether moving the focus here validates the control the focus left, and whether this control validates at all (see Validation below). A Cancel or Help button sets it to `false` |
| `Focus()` | method | — | Moves keyboard focus via the peer; a no-op while `CanFocus` is `false` |
| `Focused` | `bool` | `false` | Whether the peer currently holds keyboard focus |
| `TabIndex` | `int` | `0` | Position in the container's tab order: siblings ascend by `TabIndex` (ties keep insertion order), depth-first through nested containers — the WinForms traversal |
| `TabStop` | `bool` | per kind | Whether Tab stops here. Until assigned it follows the kind's default: focusable controls are stops; labels, panels, group boxes, picture boxes, progress bars, scroll bars and strips are not; the menu bar opts out (Alt reaches it); a radio button starts out of the order and follows its `Checked` ([radiobutton.md](radiobutton.md#keyboard)), matching WinForms |
| `ProcessCmdKey(ref Message, Keys)` | `protected virtual bool` | asks the parent | WinForms' command-key preprocessing: the form's key chain calls it on the focused control for a key that went down, before the dialog keys, menu shortcuts, `KeyDown` and the control's own handling; `true` consumes the key. The base asks the `Parent`, so an override on a container or the form sees its children's keys. The message is a `WM_KEYDOWN` (`WM_SYSKEYDOWN` with Alt) carrying the key code. A `PreviewKeyDown` handler that sets `IsInputKey` skips it |
| `ProcessDialogKey(Keys)` | `protected virtual bool` | asks the parent | After `ProcessCmdKey` declined and `IsInputKey` did not claim the key, before the form's navigation (Tab, radio arrows, Enter, Escape, F1, F10); `true` consumes it |
| `IsInputChar(char)` | `protected virtual bool` | `true` | Whether the control takes a typed character itself, asked before `KeyPress`. `false` on the buttons, `LinkLabel`, `TrackBar`, `ScrollBar`, `ToggleSwitch` and the other controls nobody types into: there a plain letter activates its mnemonic |
| `ProcessDialogChar(char)` | `protected virtual bool` | asks the parent | Gets a character the focused control does not take, before `KeyPress`; a `UserControl`, a `SplitContainer` and the form activate the mnemonic among their controls, starting after the focused one. Space activates none. `true` consumes it |
| `UseNativeWidget` | `bool?` | `null` | Whether this control realizes onto a real platform widget rather than the owner-drawn surface; `null` follows [`Application.PreferNativeWidgets`](application.md) |

### Accessibility

| Name | Type | Default | Description |
|---|---|---|---|
| `AccessibleDescription` | `string?` | `null` | A longer description announced after the name |
| `AccessibleDefaultActionDescription` | `string?` | `null` | What the default action does, the `DefaultAction` of the control's `AccessibilityObject`; kept in the sparse slots. GTK exposes it as the ATK action of an owner-drawn control; Win32 UI Automation and Cocoa have no default-action text |
| `AccessibleName` | `string?` | `null` | What assistive technology calls the control; unset, the control's `Text` is used, without the `&` of a mnemonic where the control has one (`&&` is announced as one ampersand) |
| `AccessibleRole` | `AccessibleRole` | `Default` | What the control is; unset, each control reports its own kind |
| `AccessibilityObject` | `AccessibleObject` | created on first read | The element assistive technology talks to: name, role, state, bounds, default action and, for composite controls, the inner parts as child elements |
| `CreateAccessibilityInstance()` | `AccessibleObject` (protected virtual) | a `ControlAccessibleObject` | Override to publish a control's own parts, as `DataGridView`, `TreeView` and `ListView` do |
| `QueryAccessibilityHelp` | event (`QueryAccessibilityHelpEventArgs`) | – | Raised whenever assistive technology asks the control for help (`AccessibilityObject.Help`, `GetHelpTopic`); the handler sets `HelpString`, `HelpKeyword` (a number is the topic id) and `HelpNamespace`. [`HelpProvider`](helpprovider.md) answers it for every control it shows help for. Without a handler there is no help |
| `ShowFocusCues` / `ShowKeyboardCues` | `bool` (protected internal virtual) | `true` | Whether the control's window shows focus rectangles and mnemonic underlines now — Windows and GTK hide them until the keyboard is used; `ChangeUICues` reports the change |

Help reaches the platform where the toolkit answers the accessibility queries itself — owner-drawn controls: UI Automation's help text on Win32 (the description stands in when there is no help), the ATK description on GTK (ATK has no help text of its own; an explicit description wins), `accessibilityHelp` on macOS. A native widget answers for itself and does not ask.

A control with a caption is already named — set `AccessibleName` only where the visible text is not the whole story: a toolbar button showing an icon, a close glyph, a field whose meaning lives in a separate label. Renaming a control renames it for a screen reader too, unless you named it explicitly.

This matters most for **owner-drawn** controls. A real platform widget answers for itself — a promoted [`CheckBox`](checkbox.md) tells the screen reader it is a check box with its caption, unprompted — but an owner-drawn control is a blank drawing surface to an accessibility client however carefully it is painted, so the toolkit publishes the name and role on its behalf. On GTK that goes to the widget's `AtkObject` (verified against ATK itself in `GtkAccessibilityTests`); on Win32 the name becomes the canvas window's text, which is what MSAA reads for a window it knows nothing else about.

On Win32 the role needs more than a name, because MSAA takes it from the window class — so an owner-drawn control keeps a real, invisible instance of the stock control it imitates beside it and hands out *that* window's accessible object. Windows supplies the role, name and state; the toolkit implements nothing. The shadow appears only when something first asks for accessibility information, paints nothing, and is transparent to the mouse and the keyboard, so an application nobody is reading with assistive technology never allocates one. Roles with no faithful stock control keep the generic one rather than being mapped onto an approximation. See [PRD §8](../PRD.md#8-cross-cutting-features).

#### The inner parts of composite controls

A grid, a tree or a list view paints many things a user acts on — rows, cells, nodes, items — inside one canvas. Each exposes them as child elements of its `AccessibilityObject`, the way Windows Forms does: `DataGridView` publishes its column headers, then one row per shown row (in sorted and filtered order) holding one cell per visible column, named by the cell's text; `TreeView` publishes its nodes, with the children of an expanded node only, `expanded`/`collapsed` state and *Expand*/*Collapse* as the default action; `ListView` publishes one item per row. Selection, the current cell or node, check marks and parts scrolled out of view are states of those elements, and moving them raises a notification so a screen reader follows the focus inside the control. `CheckBox`, `RadioButton` and `ToggleSwitch` report their checked state the same way.

The elements are created only when something asks for them: a control nobody reads with assistive technology allocates no accessible object at all. They are kept while the control's content stays the same, so asking twice returns the same element; changing the rows or nodes drops the cached children.

The children reach assistive technology on GTK (the canvas widget's `AtkObject` answers with ATK objects for each element, with extents, focus and the default action) and on Win32, where the canvas answers UI Automation with a provider of its own: the control is a fragment root, each part a fragment with its bounds, focus and the toggle, expand/collapse, selection-item or invoke pattern its state calls for, and focus, selection and state changes are raised as UIA events. MSAA clients keep the stock-control shadow described above. On macOS the owner-drawn control is still announced as a whole; its parts are not published there yet.

#### Accessible objects of your own

A custom control publishes the parts it paints the Windows Forms way: override `CreateAccessibilityInstance` and return a `ControlAccessibleObject` subclass whose `GetChildCount`/`GetChild` hand out `AccessibleObject`s for the parts, each with its `Name`, `Role`, `State`, `Bounds` and `Parent`. The members carry Windows Forms' meaning, so a ported control's code works unchanged:

| Member | What it does |
| --- | --- |
| `Bounds` | Where the element is, **in screen coordinates** (`RectangleToScreen` of a client rectangle); empty while not shown |
| `HitTest(x, y)` | The child at a screen point, the element itself, or `null`; by default the first shown child whose bounds hold the point. The platform asks it to find the element under the pointer, so a list of a million rows answers from its own hit test |
| `Navigate(AccessibleNavigation)` | First/last child, next/previous sibling in the parent's order, or the nearest sibling up/down/left/right; a control's own element walks the control tree |
| `Select(AccessibleSelection)` | Take the focus or the selection, extend it, add or remove the element; `ListView` items and `TreeView` nodes do all of them |
| `GetSelected()`, `GetFocused()` | The selected and the focused child |
| `KeyboardShortcut` | "Alt+S" for a caption marked `&Save`; a text box takes the label's in front of it |
| `Name`, `Value` (settable) | Setting a control element's name sets `AccessibleName` |
| `RaiseLiveRegionChanged()` | Announces the element's name; the owner (or the element) must implement `IAutomationLiveRegion`, as `Label` does |
| `RaiseAutomationNotification(kind, processing, text)` | Has a screen reader say the text: a UI Automation notification on Windows, a live-region announcement elsewhere |
| `ControlAccessibleObject.NotifyClients(event[, childID])`, `Control.AccessibilityNotifyClients(event, childID)` | Raises an `AccessibleEvent` for the element or its child by index (a negative id is the control itself); nothing happens before a client has asked for the element |

`AccessibleRole`, `AccessibleStates` and `AccessibleEvent` have every value Windows Forms has (the events numbered as its `AccessibleEvents`); each backend says what its platform has a word for. The importer writes `ControlAccessibleObject` for every control's nested accessible object (`Control.ControlAccessibleObject`, `CheckBox.CheckBoxAccessibleObject`, …) and `AccessibleEvent` for `AccessibleEvents`.

#### Testing the tree a screen reader sees

`AccessibilityTreeTests` reads whole windows back through each platform's assistive-technology API, never through the toolkit's own objects, and compares the result with committed snapshots under `NativeForms.Tests/Accessibility/Snapshots/` (`*.atspi.txt`, `*.uia.txt`, `*.ax.txt`). Each line is one element: the role in the platform's own words, the name in quotes and the stable states (`disabled`, `checked`, `mixed`, `expanded`, `collapsed`, `focusable`, `selected`, …), indented by depth.

| Platform | Read through | Where |
| -------- | ------------ | ----- |
| Linux (GTK) | AT-SPI over D-Bus (GDBus), from a second thread while the GTK loop answers | in the test process; needs a display and an AT-SPI bus: `xvfb-run -a dbus-run-session -- dotnet test …` |
| Windows | UI Automation client (`IUIAutomation`, control-view walker), from an MTA thread | in the test process |
| macOS | an `AXUIElement` client, as VoiceOver is one (`AXChildren`, `AXRole`, `AXTitle`, `AXDescription`, `AXValue`, …) | in the test process, on a gallery process started with `--a11y-show NAME`; needs the accessibility permission (System Settings, Privacy & Security, Accessibility), which a hosted CI runner has |

The cases are one window per control (`AccessibilityCases` in the demo) and the gallery's Basics page; a further pass opens every gallery page and fails on an element with an unknown role, or on a button, check box, radio button, link, tab or menu item without a name (the inner parts a native widget makes for itself, such as a combo box's arrow, are exempt). Elements that are not on screen, such as the other pages of a tab control or rows scrolled away, are left out of the dumps. A mismatch, or a case with no snapshot yet, fails with the tree that was read. `NATIVEFORMS_UPDATE_A11Y_SNAPSHOTS=1` rewrites this machine's snapshot file instead. Without a display or an AT-SPI bus, the Linux fixture reports itself ignored, and so does the macOS one without the permission; on CI a missing permission fails.

### Keyboard navigation

Tab and Shift+Tab walk the tab order described above. `Ctrl+Tab`/`Ctrl+Shift+Tab` switch the pages of the innermost [`TabControl`](tabcontrol.md) containing the focused control — from anywhere inside a page, not only when the header has focus — and are left alone when there is no tab control above, so they stay available to an application that wants them.

`SelectNextControl(Control?, bool forward, bool tabStopOnly, bool nested, bool wrap)` drives the same traversal from code, so a program moving focus itself and a user pressing the key cannot disagree. Called on a container it stays inside that container (from its first control when the start is outside it); `nested: false` considers the container's own children only; on a [`Form`](form.md) it walks the whole form. Off a form it moves nothing and returns `false`.

Tab and Shift+Tab ask each [`UserControl`](usercontrol.md) and [`SplitContainer`](splitcontainer.md) around the focused control, innermost first, through its overridable `ProcessTabKey(bool forward)`, then the form's: as in WinForms, a container moves the focus to its next control and declines past its last one (no wrap), and the form's walk wraps. An override returning `true` keeps the key.

### Native-widget promotion

`UseNativeWidget` is a preference, never an override of the truth: a control is promoted only while its properties stay inside what the platform widget can express, and a backend without such a widget declines regardless — the owner-drawn painter is always the fallback. Controls with no platform counterpart ignore it entirely.

Assigning it on a realized control does **not** swap the peer: a form already on screen should not change its rendering out from under the user. A property change that crosses the eligibility line does, because there the alternative is drawing something wrong; that swap is state transparent, keyboard focus included. Which controls take part, and the gate for each, is in [PRD §12](../PRD.md#12-native-peer-promotion-opt-into-real-widgets-where-the-platform-has-one).

Setting it to `false` is the escape hatch for a host that imposes a size a platform widget will not accept — [`ToolStripControlHost`](toolstrip.md) does exactly that, because a toolbar row is shorter than several desktops will draw a combo box in.

### Appearance (ambient)

`Font`, `ForeColor`, `BackColor` and `Cursor` are **ambient**, exactly like WinForms: an unset control inherits the nearest ancestor's explicit value and finally the theme (cursor: `Cursors.Arrow`). `ResetFont()`/`ResetForeColor()`/`ResetBackColor()`/`ResetCursor()` return an explicitly set control to the ambient value, as `Cursor = null` does. `Cursor.Position` reads the pointer's screen position outside a mouse event; `PointToClient(Cursor.Position)` gives it in a control's client space. `Cursor.Current` sets a cursor on every open form at once, the WinForms busy-cursor idiom (`Cursor.Current = Cursors.WaitCursor; … Cursor.Current = Cursors.Default;`); `Default` or `null` gives each control its own cursor back. `new Cursor(stream)` and `new Cursor(fileName)` load a `.cur`, `.ani` or image as `Cursor.FromBytes` does; `HotSpot` and `Size` describe it (a stock cursor reports the system cursor size), and `Tag` and a no-op `Dispose()` are there for WinForms code. `==` compares stock cursors by shape and bitmap cursors by instance. Setting `Cursor.Position` moves the pointer, `Cursor.Clip` confines it (Win32 only; elsewhere it is kept and reads back, see [backends](../backends.md)), and `Cursor.Hide()`/`Show()` hide it over every open form until as many shows follow, done in the core with a transparent cursor so every backend behaves the same. `Cursors.NoMove2D`/`NoMoveHoriz`/`NoMoveVert`, the eight `Pan…` shapes and `UpArrow` are bitmap cursors the core draws once on first use, because no platform ships them under one name. The compatibility package's `Draw`/`DrawStretched` paint a bitmap cursor on a GDI+ `Graphics`; a stock cursor is the platform's and draws nothing. The Win32 cursor handle (`new Cursor(nint)`, `Handle`, `CopyHandle()`) and `new Cursor(Type, string)`, which finds a resource through reflection, are out of scope: read the resource as a stream instead. The rarely-set slots live in one lazily allocated object, so all-default controls pay a single null reference.

### Background image

| Member | Description |
|---|---|
| `BackgroundImage` | An `IImage` painted over `BackColor` behind the content and children; `null` (default) for none. Not ambient. Owner-drawn surfaces paint it (panels, group boxes, tab pages, user controls, labels, buttons on their face, check boxes, radio buttons, picture boxes under the image, split containers, list views, tool/menu/status strips); a control that would otherwise be a platform widget is drawn by the toolkit while it has one. A `Form` hands it to its window, which paints it behind every child on Win32, GTK and Cocoa. An `AnimatedImage` shows the frame current when it paints |
| `BackgroundImageLayout` | `ImageLayout.None` (top-left at its own size, top-right right to left), `Tile` (default; repeats from the top-left corner), `Center` (centred; a larger image starts at the corner), `Stretch` (fills the client area), `Zoom` (largest aspect-preserving fit, centred). A `ListView` defaults to `None`, its WinForms untiled picture |
| `OwnerDrawnControl.PaintBackground(PaintEventArgs, Rectangle)` | What an owner-drawn `OnPaint` calls first: fills `BackColor` and paints the background image, clipped, without allocating (a tiled image is one draw per visible tile) |
| `OwnerDrawnControl.OnPaintBackground(PaintEventArgs)` | The overridable background, as WinForms': the base is `PaintBackground` over the client rectangle. Panels (before `OnPaint`), labels, link labels, check and radio boxes, group boxes and list views paint theirs through it, so a subclass replaces or drops it. Other controls paint their whole face in `OnPaint`; the importer has a converted control's `OnPaint` call it first, since WinForms paints the background before `OnPaint` |

### Right to left

Two switches, as in Windows Forms. `RightToLeft` (ambient, `Inherit` by default) turns the text
around: reading order, alignment, which side a check box or radio glyph sits on. `RightToLeftLayout`
mirrors the coordinate system and lives on the controls WinForms offers it on — `Form`, `TabControl`,
`TreeView`, `ListView`, `ProgressBar`, `TrackBar`, `DateTimePicker`, `MonthCalendar` (and
`ToolStripProgressBarItem` in a strip). It takes effect only where `RightToLeft` resolves to `Yes`:

- **A form** places its children mirrored across its client width: a control at `Left = 10` sits
  10 px from the right edge, `Dock = Left` fills the right edge, a left anchor holds the right edge.
  Containers inside inherit the layout and mirror their own children while they are right to left;
  one set to `RightToLeft.No` is placed mirrored but keeps its children left to right. The logical
  `Bounds` never change, so code reads the same coordinates either way.
- **A tree, list, tab strip, gauge or date control** mirrors its own surface: it paints through a
  mirroring `IGraphics` (text stays readable — its box is reflected and its alignment swaps, images
  keep their orientation, one shared wrapper so a repaint allocates nothing), its mouse coordinates
  and invalidated regions run from the right, and its hosted children (tab pages, the label editor)
  follow. A promoted native widget is mirrored by the platform: `WS_EX_LAYOUTRTL` on Win32,
  `gtk_widget_set_direction` on GTK, `userInterfaceLayoutDirection` on Cocoa.

`ToolStripItem.RightToLeftAutoMirrorImage` flips an item's icon in a right-to-left strip, and
`ErrorProvider.RightToLeft` puts its icons on the other side of their controls.

### Painting

| Method | Description |
|---|---|
| `Invalidate()` / `Invalidate(Rectangle)` | Requests a repaint (of a sub-region). Owner-drawn controls forward to their canvas; native-widget controls repaint through the platform and treat this as a no-op |
| `Refresh()` | Invalidates the whole control. Unlike WinForms the repaint is **not forced synchronously** — it arrives with the platform's next paint cycle |
| `CreateGraphics()` | A `ControlGraphics` (an `IGraphics`; dispose it) for measuring text and drawing outside the paint. It measures on every backend, realized or not. Win32 draws at once on the window, and the next repaint erases it. GTK 3 and Cocoa replay the drawing over an owner-drawn control's painting until it is next invalidated, and drop it on a native control ([backends.md](../backends.md#drawing-outside-a-paint)) |

### Drag and drop

| Member | Description |
|---|---|
| `AllowDrop` (`bool`, default `false`) | Opts the control in as a drop target; only opted-in controls are hit-tested and raise the drag events. On Windows, drops from other applications need `[STAThread]` on `Main` (see [../backends.md](../backends.md)) |
| `DoDragDrop(object data, DragDropEffects allowedEffects)` | Starts an in-process drag with this control as the source. **Returns `void` and returns immediately** — unlike WinForms there is no nested message loop and no final-effect return value; the drag rides the source's captured mouse stream. The source must be a realized owner-drawn control; OS-level (cross-process) drag-and-drop is tracked in [../PRD.md](../PRD.md) §8 |
| `DragEnter` / `DragOver` / `DragLeave` / `DragDrop` | The target-side events, carrying `DragEventArgs` (`Data`, `AllowedEffect`, settable `Effect`, `X`/`Y`, `KeyState` as `QueryContinueDrag` combines it) and the settable drop description `DropImageType` (`DropImageType`: `Invalid` — none, the default — `None`, `Copy`, `Move`, `Link`, `Label`, `Warning`, `NoImage`), `Message` (`%1` stands for the token) and `MessageReplacementToken`. A description a target sets stays for the rest of its hover, so its next `DragOver` and its `DragDrop` start with it; leaving the target clears it. Windows shows it under the shell's drag image of an OLE drag over the window; see [../backends.md](../backends.md#drop-descriptions) |
| `DoDragDrop(object data, DragDropEffects allowedEffects, IImage? dragImage, Point cursorOffset, bool useDefaultDragImage)` | Starts a drag as above with a drag image; the operating system shows it once the drag is handed over (see [../backends.md](../backends.md#drag-images)), an in-process drag shows cursors only |
| `DoDragDropAsJson<T>(T data, DragDropEffects allowedEffects)` / `DoDragDropAsJson<T>(T data, DragDropEffects allowedEffects, IImage? dragImage, Point cursorOffset, bool useDefaultDragImage)` | Starts a drag as `DoDragDrop` does with the payload in a `DataObject` under the full name of `T` (`DataObject.SetDataAsJson<T>`); a target reads it with `TryGetData<T>`. The object is handed over as it is, not serialized: JSON for an arbitrary `T` needs reflection, which NativeAOT does not allow |
| `GiveFeedback` | Source-side: raised after every hover step with `GiveFeedbackEventArgs` (`Effect` under the pointer, settable `UseDefaultCursors`, `DragImage`, `CursorOffset`, `UseDefaultDragImage`). For a drag handed to the operating system it follows OLE's `IDropSource::GiveFeedback` on Win32 (clearing `UseDefaultCursors` keeps OLE's drag cursors off) and GDK's `action-changed` on GTK 3.20+ |
| `QueryContinueDrag` | Source-side: raised on every pointer move, key and release of the drag with `QueryContinueDragEventArgs` (`KeyState` — 1 left, 2 right, 4 Shift, 8 Ctrl, 16 middle, 32 Alt — `EscapePressed`, settable `Action`). `Action` arrives as the default — `Cancel` for Escape, `Drop` for the release, `Continue` otherwise — and the handler's answer decides: cancel early, drop at once, or keep dragging past the release. Keys pressed during a drag go to the drag, not the control. A handed-over drag on Win32 asks through OLE's `IDropSource::QueryContinueDrag` |

### Threading

| Member | Description |
|---|---|
| `BeginInvoke(Action)` | Queues the action onto the UI thread and returns an `IAsyncResult` immediately; throws `InvalidOperationException` when no loop is running and the control is unrealized |
| `EndInvoke(IAsyncResult)` | Waits for a `BeginInvoke` to finish and rethrows what it threw. On the UI thread it handles events until the action ran |
| `Invoke<T>(Func<T>)` | `Invoke` that returns the function's result |
| `Invoke(Action)` | Runs the action on the UI thread and blocks; inline when already there (or no loop). Exceptions propagate to the caller |
| `Invoke`/`BeginInvoke(Action<T1[, T2[, T3]]>, args)` | The same with up to three arguments, evaluated at the call; what the importer makes of WinForms' `Invoke(Delegate, params object[])` |
| `InvokeAsync(Action \| Func<T> \| Func<CancellationToken, ValueTask[<T>]>, CancellationToken)` | Queues the work onto the UI thread; the task completes when it ran, with its result, faults with what it threw, and is cancelled when the token was before it started |
| `InvokeRequired` | `true` only while a message loop runs on another thread; `false` outside `Application.Run`, matching the WinForms convention for a handle-less control |

### Other members

| Member | Description |
|---|---|
| `Handle` | The native object behind the control, for interop the toolkit does not cover: the HWND on Windows, the `GtkWidget*` on GTK, the `NSView*` on macOS — for a `Form` the top-level window (HWND, `GtkWindow*`, `NSWindow*`). `0` until the control is realized and again after its peer is disposed; reading it never forces realization. An owner-drawn control's handle is its canvas. Can change over the control's life (see `HandleDestroyed`) |
| `IsHandleCreated` | Whether the control currently has its native peer |
| `Created` | Whether the control has its native peer and `OnCreateControl` has run (a bit of the packed state) |
| `ParentForm` / `Contains(Control)` / `ContainsFocus` | The parent-chain queries of WinForms: the form the parent sits on (`null` for a top-level form; an MDI child's container), whether a control is a child at any depth (not the control itself), and whether the control or a child has the keyboard focus (read from the form's active control, no walk) |
| `Capture` | Whether the control holds the mouse: an owner-drawn control does from a button press on it until the release. Setting `false` gives it up at once (raising `MouseCaptureChanged`; the release that follows is no click): Win32 releases the window's capture, GTK and Cocoa keep the press's implicit grab until the button goes up, so moves still arrive. Setting `true` takes no capture without a press. A native widget keeps its own capture and reads `false` |
| `Dispose()` / `Dispose(bool)` / `IsDisposed` / `Disposing` | Every control is `IDisposable`. `Dispose()` runs the `protected virtual Dispose(bool disposing)` once: the base leaves the parent (releasing the peer of the whole subtree), disposes the children, then sets `IsDisposed`; `Disposing` is true for the whole call. A custom control releases its own state in an override and calls the base last, while its handle still exists. A second call does nothing |
| `CreatePopup()` | Creates a floating `IPopupPeer` owned by the control's form window — the surface the built-in drop-downs use — for an application completion list, fly-out or tip. Owned, it stays with the form and does not grey it out; `LightDismiss` (on by default) closes it on an outside click, grab loss or Escape and raises `Dismissed`. Paint it through its `Paint` event, place it with `ShowAt` (screen coordinates, e.g. from `PointToScreen`), dispose it when done. Throws `InvalidOperationException` until the form has been shown |
| `FindForm()` | The form this control sits on (itself for a form), or `null` while unparented |
| `TopLevelControl` | The top-level form this control sits in (itself for one), passing over a form that is not `TopLevel`; `null` in none |
| `GetTopLevel()` / `SetTopLevel(bool)` (protected) | Whether the control is a top-level window — a form with `TopLevel` on; only a form can turn it on |
| `GetContainerControl()` | The nearest `IContainerControl` up the parent chain — a `Form`, `UserControl` or `SplitContainer`, which keep an `ActiveControl` and take `ActivateControl(control)` — a container answering with the one around it; `null` outside any |
| `LogicalToDevice(int)` / `LogicalToDevice(Size)` | Scales logical (96-DPI) pixels by the backend's DPI scale; identity before realization. The compatibility package offers it as WinForms' `LogicalToDeviceUnits` |
| `DeviceDpi` | The dots per inch the control is drawn at: 96 × the backend's DPI scale, 96 before realization |
| `Scale(SizeF factor)` | Scales this control and its descendants (bounds, margins, paddings) under one layout suspension, each length rounded as Windows Forms rounds it (`(int)Math.Round(value * factor)`: location and size on their own, half to even); anchored children are not moved twice. Throws for a non-positive or non-finite factor. `Form.AutoScaleMode` calls it for you |
| `CreateControl()` | Realizes the control now when its parent is realized and it is not (WinForms forces the handle); otherwise a no-op, the form realizes it when it is shown |
| `ScaleControl(SizeF, BoundsSpecified)` / `GetScaledBounds(Rectangle, SizeF, BoundsSpecified)` (protected virtual) | The scaling hooks `Scale` runs for each control, `BoundsSpecified.All` here; the two-argument `ScaleControl` calls the one-argument one, so either override takes part, and the bounds come from `GetScaledBounds` (the parts not specified kept) |
| `RescaleConstantsForDpi(int, int)` (protected virtual) | The display scale changed: old and new DPI, on the form and then on every descendant before `DpiChangedBeforeParent`; does nothing by default |
| `Select(bool directed, bool forward)` (protected virtual) | What `Select()` (undirected) and the form's Tab and initial-focus walk (directed, with the direction) call; focuses the control by default |
| `ProcessMnemonic(char)` (protected internal virtual) | The form offers a mnemonic (the upper-case letter or digit, typed with Alt, or alone while a control has the focus that takes no characters) to each visible, enabled control in tab order, starting after the focused one, before a button clicks or a label passes the focus on; `false` by default |
| `SetClientSizeCore(int, int)` / `SizeFromClientSize(Size)` (protected virtual) | What setting `ClientSize` runs: the size whose client area is the given one |
| `UpdateBounds(x, y, width, height[, clientWidth, clientHeight])` / `UpdateBounds()` (protected) | Adopts bounds without writing them to the widget, raising the move and resize events (the client size follows from the bounds); the parameterless one has nothing to re-read, the bounds being the widget's already |
| `OnParentBackColorChanged` … `OnParentDataContextChanged` (protected virtual) | The parent's back colour, fore colour, font, cursor, enabled state, visibility, direction, background image, binding context or data context changed; the default raises the control's own `…Changed` when it inherits the value (a background image always), which tells its children in turn. An override that skips the base stops the notification there |
| `WndProc(ref Message)` / `DefWndProc(ref Message)` | `protected virtual`: the control's window messages — every one on Win32, the synthesized input messages on GTK and Cocoa, the canvas input of an owner-drawn control everywhere. `base.WndProc` runs the toolkit's handling and the platform's, `DefWndProc` the platform's only; an override that calls neither swallows the message ([backends.md](../backends.md#wndproc-on-forms-and-native-controls)) |
| `ScaleControl(SizeF factor)` | `protected virtual`: scales the control's own pixel state. Override to scale state of your own (call the base), or to keep a computed size |
| `PerformClick()` | Raises `Click` programmatically — a **no-op while the control is not effectively `Enabled` and `Visible`**, the WinForms contract a disabled dialog button relies on. On a `Button` or `RadioButton` whose `CausesValidation` is set it validates the form's active control first and does not click when that fails (unless its container is `EnableAllowFocusChange`) — so Enter on an invalid field does not press the `AcceptButton` |
| `PointToScreen(Point)` | Maps a client-space point to screen coordinates; throws `InvalidOperationException` before realization |
| `PointToClient(Point)` | Maps a screen point (e.g. `DragEventArgs.X/Y`) into client space; the inverse of `PointToScreen` |
| `RectangleToScreen(Rectangle)` / `RectangleToClient(Rectangle)` | Translate a rectangle's location between client and screen space; the size is kept |
| `GetNextControl(Control?, bool forward)` | The control after (or before) one in this control's subtree, in tab order: siblings by `TabIndex`, each child followed by its own children; hidden, disabled and non-tab-stop controls count, the walk does not wrap (`null` past either end); `null` or a control outside the subtree starts at this control. A nested `UserControl` is walked into |
| `ResetText()` | Empties `Text` |
| `CanSelect` / `IsMirrored` | Whether the control could take the focus (its kind takes it, it and its ancestors are visible and enabled; no peer needed), and whether its client coordinates run right to left |
| `ResetBindings()` / `ResetRightToLeft()` / `Invalidate(Rectangle, bool invalidateChildren)` / `Scale(float, float)` | Removes every binding; inherits the direction again; repaints a part and, asked to, the children under it; scales by two factors |
| `CompanyName` / `ProductName` / `ProductVersion` | The application's (`Application.CompanyName`, …); WinForms reads the assembly of the control's type, NativeForms the application's |
| `static DefaultBackColor` / `DefaultForeColor` / `IsMnemonic(char, string)` | The theme's control colours; whether an `&` marks the letter in the text (case ignored, `&&` literal) |
| `FontHeight` (protected) | The height of a line of `Font`, measured by the platform; an assigned value holds until the font changes (sparse slots) |
| `ResetMouseEventArgs()` / `NotifyInvalidate(Rectangle)` / `InvokePaint`, `InvokePaintBackground`, `InvokeOnClick`, `InvokeGotFocus`, `InvokeLostFocus` (protected) | Lets `MouseHover` fire again while the pointer stays; raises `Invalidated` without repainting; runs another control's handlers |
| `RtlTranslateAlignment` / `RtlTranslateContent` / `RtlTranslateHorizontal` / `RtlTranslateLeftRight` (protected) | An alignment mirrored left to right while the control is right to left (WinForms' `HorizontalAlignment` is a left, centre or right column of `ContentAlignment` here) |
| `DefaultCursor` / `DefaultMargin` / `DefaultPadding` / `DefaultMinimumSize` / `DefaultMaximumSize` / `ScaleChildren` (protected virtual) | A control kind's starting cursor (it goes before the parent's, as WinForms), margin, padding and size limits, read once from the constructor like `DefaultSize`; whether `Scale` scales the children |
| `GetChildAtPoint(Point[, GetChildAtPointSkip])` | The topmost direct child whose bounds hold the client point, optionally skipping invisible, disabled or transparent ones, or `null` |
| `BringToFront()` / `SendToBack()` | Moves the control to the top or the bottom of its parent's z-order (the end or the start of `Controls`) and lays the parent out again. The same on every platform |
| `Show()` / `Hide()` / `Select()` | `Visible = true`, `Visible = false`, and `Focus()` |
| `SetVisibleCore(bool)` (protected virtual) | What assigning `Visible`, `Show()` and `Hide()` run: the own flag, the native widget and `VisibleChanged`. Override to veto or delay a change. A form's window is shown by `Form.Show`, `ShowDialog` and `Application.Run`, which do not run it (the import keeps a form's override and notes that) |
| `Update()` | Paints pending invalidations now by handling waiting events |
| `Controls.Find(key, searchAllChildren)` | The controls named `key`, ignoring case, depth first |
| `Controls.IndexOf(child)` / `GetChildIndex(child[, throwException])` / `SetChildIndex(child, index)` | A child's position, and moving it there (-1 or past the end: last); the position is the docking order, and the native children restack in it |
| `Controls.RemoveAt(index)` / `Controls[key]` / `IndexOfKey(key)` / `ContainsKey(key)` / `RemoveByKey(key)` / `Owner` | Removing by position, finding (`null` when none) and removing by `Name` (ignoring case), and the control the collection belongs to |
| `static DefaultFont` | The font of a control that sets none: the application's theme font, else the desktop's |
| `static FromHandle(nint)` / `FromChildHandle(nint)` | The realized control of an open form whose native widget is the handle, or `null` |
| `static ModifierKeys` / `MouseButtons` / `MousePosition` | The modifier keys and mouse buttons held now, and the pointer's screen position, asked of the platform (`GetKeyState`, GDK's keymap and pointer, `NSEvent`) |
| `static IsKeyLocked(Keys)` | Whether Caps Lock, Num Lock, Scroll Lock or the Insert toggle is on, asked of the platform: `GetKeyState` on Win32 (all four), GDK's keymap on GTK (no Insert toggle, always off), `NSEvent` on macOS (Caps Lock only; a Mac has no other toggle). Another key throws `NotSupportedException`, as WinForms |

### Events

| Event | Description |
|---|---|
| `Click` | Raised when the control is activated by the user (native click, checkbox toggle, `PerformClick`) |
| `DragEnter` / `DragOver` / `DragLeave` / `DragDrop` | See drag and drop above |
| `KeyDown` / `KeyUp` / `KeyPress` | Raised for keys while the control has the focus, **before** the control acts on them — a handler that sets `Handled` keeps the key from the control (an editable `ComboBox` claiming Enter, a grid ignoring a letter). Keys the form's dialog-key chain consumes (Tab, Enter → `AcceptButton`, Escape → `CancelButton`, shortcuts, mnemonics) never arrive unless `PreviewKeyDown` claims them. Owner-drawn controls raise all three; composites hosting an editor (`ComboBox` in `DropDown` style, `SearchBox`, the up-downs, the path pickers) raise all three for keys typed into the editor (`SearchBox` and the path pickers `KeyDown` only); a native `TextBox` (and `MaskedTextBox`, `RichTextBox`) raises all three, `KeyPress` once per typed character before it goes in ([TextBox](textbox.md#notes)); the other native widgets raise all three too, except the `WebView`, whose page keeps its keys |
| `PreviewKeyDown` | Raised for a key going down **before** the form's dialog-key chain. A handler that sets `IsInputKey` claims the key, so `KeyDown` receives it instead of Tab navigation, `AcceptButton`, `CancelButton`, shortcuts or mnemonics — how an app-owned popup beside an editor takes Up/Down/Enter/Tab/Escape while the editor keeps focus. Raised by owner-drawn controls and native widgets on a form or in a drop-down |
| `Enter` / `GotFocus` | Raised when focus arrives, in that order (the WinForms order). Containers along the way raise `Enter` when focus enters their subtree from outside, outermost first |
| `LostFocus` / `Leave` | Raised when focus departs — **`LostFocus` first, then `Leave`**, mirroring the WinForms firing order on the departing control. Containers raise `Leave` when focus leaves their subtree entirely, innermost first |
| `Resize` / `SizeChanged` | Raised (in that order) whenever the size part of `Bounds` changes — programmatically, by Anchor/Dock layout or by a native resize — after the control's own layout pass. A move alone raises neither |
| `Move` / `LocationChanged` | Raised (in that order) whenever the location part of `Bounds` changes, before the size events when both change. A resize alone raises neither |
| `Disposed` | Raised once, after `Dispose()` has run |
| `HandleCreated` / `HandleDestroyed` | Raised when the native peer has been created and flushed (after the children's, so their handles exist too), and just before it is disposed (handle still valid). Register and unregister native interop here |
| `MouseDoubleClick` / `DoubleClick` | Raised on a double-click over an owner-drawn control (detected from press timing and slop) |
| `MouseDown` / `MouseUp` / `MouseWheel` | Raised on button presses, releases and wheel turns over an **owner-drawn** control; native widgets consume these themselves. The wheel's arguments are a `HandledMouseEventArgs`, as in WinForms: a turn the control has no use for climbs to the containers around it, which raise `MouseWheel` too, until one scrolls or a handler sets `Handled` |
| `MouseMove` / `MouseEnter` / `MouseLeave` | Raised as the pointer moves over, enters and leaves the control — for every control, native or owner-drawn |
| `TextChanged` | Raised after `Text` changes to a different value (realized or not) |
| `BackColorChanged` / `ForeColorChanged` / `FontChanged` / `CursorChanged` | Raised after the **effective** ambient value changed — set or reset here, inherited from an ancestor that changed, or picked up by being added to (or removed from) a container. A child with its own value hears nothing when its parent's changes. Realizing or unrealizing is never reported as a change |
| `BackgroundImageChanged` / `BackgroundImageLayoutChanged` | Raised after `BackgroundImage` (another image) or `BackgroundImageLayout` changed; assigning the current value raises nothing |
| `EnabledChanged` | Raised after the effective `Enabled` changed — on the control, and on every descendant enabled on its own when an ancestor flips. Flipping the own flag under a disabled ancestor raises nothing |
| `VisibleChanged` | Raised after the effective `Visible` changed. Showing a container raises it on the descendants that come into view with it; hiding one raises it on the container only (the WinForms rule). A container that hides its content wholesale — a collapsed `Expander` or `SplitContainer` panel — raises nothing on the children it hides |
| `RightToLeftChanged` | Raised after the resolved text direction changed (set here or inherited); `Inherit` → the value inherited anyway raises nothing |
| `DockChanged` / `MarginChanged` / `PaddingChanged` / `TabIndexChanged` / `TabStopChanged` / `ContextMenuStripChanged` | Raised after the property changed to a different value; `Dock` and `Padding` after the layout they cause. Assigning `TabStop` its per-kind default raises nothing |
| `ClientSizeChanged` | Raised after `SizeChanged` whenever the size changes — the client area is the whole control on every backend (a form's frame belongs to its window) |
| `ParentChanged` | Raised after the control joined or left a `ControlCollection`, before the ambient changes the move causes |
| `ControlAdded` / `ControlRemoved` | Raised on the container with a `ControlEventArgs`, after the child is parented (or cleared), realized or torn down, laid out and has heard its own `ParentChanged` and ambient changes. The arguments are reused for the next child: read `e.Control` inside the handler |
| `Layout` | Raised for every layout pass, **before** the layout engine runs, with a `LayoutEventArgs` naming the control and property that asked (`"Bounds"`, `"Dock"`, `"Padding"`, `"Parent"`, `"Visible"` …); `PerformLayout(Control?, string?)` names a cause of your own. A suspended pass raises it once on `ResumeLayout`, without a cause |
| `Invalidated` | Raised after every `Invalidate()` / `Invalidate(Rectangle)` / `Refresh()`, with an `InvalidateEventArgs` whose `InvalidRect` is the part to repaint in client coordinates (the client rectangle for the whole control); native widgets raise it too, though their repaint is the platform's. `OnInvalidated` runs even without a subscriber; the arguments are reused, keep the rectangle |
| `Paint` | Raised after an owner-drawn control's `OnPaint`, on the same `PaintEventArgs`, so a handler draws on top — also from `DrawTo`. **Not raised for native widgets** (`Button`, `Label`, `TextBox`, `RichTextBox`, `Form`, promoted controls) on any backend: see [../backends.md](../backends.md#events-the-platform-keeps) |
| `MouseClick` | Raised for a button pressed and released over an owner-drawn control — any button — in the WinForms order `Click` → `MouseClick` → `MouseUp`; a release off the control or the one completing a double-click raises none |
| `MouseHover` | Raised once per entry after the pointer rests for 400 ms; every control, over the same pointer channel as `MouseMove` |
| `MouseCaptureChanged` | Raised when an owner-drawn control loses the mouse its press captured: after the release (following `MouseUp`), when a drag is handed to the operating system, and when the platform takes the mouse mid-press (`WM_CAPTURECHANGED` on Win32, `grab-broken-event` on GTK) — that press then sees no release and no `MouseClick` |
| `ChangeUICues` | Raised on every control of a form, the form first, when its window starts or stops showing focus rectangles or keyboard cues (`UICuesEventArgs`: `ShowFocus`, `ShowKeyboard`, `ChangeFocus`, `ChangeKeyboard`) — `WM_UPDATEUISTATE` on Win32, GtkWindow's `focus-visible`/`mnemonics-visible` on GTK. macOS always shows both and never raises it |
| `GiveFeedback` / `QueryContinueDrag` | See drag and drop above |
| `SystemColorsChanged` | Raised on every control of a shown form after the desktop theme or colours changed, or `Application.Theme` was replaced |
| `DpiChangedBeforeParent` / `DpiChangedAfterParent` | Raised on every control of a shown form (not the form) when the window's display scale changes: all *Before* events first, then all *After* events |
| `DataContextChanged` | Raised after the effective `DataContext` changed (see below) |
| `BindingContextChanged` | Raised after the effective `BindingContext` changed: set here or on an ancestor, or by joining or leaving a parent (see below) |
| `CausesValidationChanged` | Raised after `CausesValidation` changed |
| `Validating` / `Validated` | Raised when the control is validated (see below); `Validating` carries a `CancelEventArgs` whose `Cancel` rejects the value, and `Validated` follows only when nobody cancelled |

`OnClick`/`OnTextChanged`/`OnGotFocus`/`OnLostFocus`/`OnEnter`/`OnLeave`/`OnDrag…`/`OnResize`/`OnSizeChanged`/`OnMove`/`OnLocationChanged`, and `On…Changed`/`OnControlAdded`/`OnControlRemoved`/`OnMouseClick`/`OnMouseHover`/`OnSystemColorsChanged`/`OnDpiChanged…Parent`/`OnParentChanged` for the events above, are the `protected virtual` raisers for subclasses; the fan-out to inheriting descendants does not depend on an override calling the base — a custom control overrides `OnResize` to re-measure when it is docked or anchored. `OnHandleCreated`/`OnHandleDestroyed` raise the handle events. `OnCreateControl()` runs once in a control's life, the first time it gets its peer: after `OnHandleCreated`, with the children's peers in place; a peer swap or a removal and re-add does not run it again (Win32, GTK, Cocoa and headless realize through the same core path). `OnKeyDown`/`OnKeyUp`/`OnKeyPress` are the control's **own** key handling instead: the public event has already fired by the time they run, and they run only when no handler set `Handled`.

### Validation

The Windows Forms model. When the focus moves to a control whose `CausesValidation` is set, the control
the focus left raises `Validating` and, unless a handler sets `e.Cancel`, `Validated` — after its own
`LostFocus`/`Leave` and before the new control's `Enter`/`GotFocus`. Its containers are validated too, up
to the one it shares with the new control: moving within a `GroupBox` validates the field, leaving the
box validates the field and then the box. A field left for a control that does not cause validation (a
Cancel button) is not validated then; it waits, and the next move to a control that does validates it.

What a cancel does is the `AutoValidate` of the field's nearest `Form` or `UserControl`:

| `AutoValidate` | On a focus change | `ValidateChildren` / `Validate` |
|---|---|---|
| `EnablePreventFocusChange` (a form's default) | validates; a cancel puts the focus back, and the target raises none of its focus events | validates |
| `EnableAllowFocusChange` | validates; the focus moves on anyway | validates |
| `Disable` | never validates | validates |
| `Inherit` (a user control's default) | as the enclosing form or user control | — |

```csharp
amount.Validating += (_, e) => {
  e.Cancel = !decimal.TryParse(amount.Text, out _);
  errors.SetError(amount, e.Cancel ? "Enter an amount." : "");
};
cancel.CausesValidation = false;               // the user may leave an invalid form
ok.Click += (_, _) => { if (this.ValidateChildren()) this.Close(); };
```

A click whose press validation refused the focus is dropped, as in Windows Forms: the field keeps the focus,
`Click` and `MouseClick` stay out, and a check box, switch or split button does nothing (a platform check box
that toggled itself is set back). A [`LinkLabel`](linklabel.md) raises no `Click` either, but `LinkClicked` still
arrives, as it does in Windows Forms. A click on a button that takes no focus
(a macOS push button) validates first, like `PerformClick`. A modeless
form validates before it closes: `FormClosing` arrives with `Cancel` already set when the field is not
valid, and a handler may clear it to close anyway. The form runs all of this from the focus
notifications every backend's peers send, so it behaves the same on Win32, GTK and Cocoa. Like the
other events, the three cost a control nothing until they are subscribed; `CausesValidation = false` is
one attached entry.

### DataContext

`DataContext` (`object?`, default `null`) is the WinForms (.NET 7+) binding root: **ambient**, so a control without its own returns its parent's, and assigning `null` clears the own value so it inherits again. `BindDataContext` binds against it and follows every change — set here, on an ancestor, or by moving the control under another parent:

```csharp
panel.DataContext = person;
nameLabel.BindDataContext<Label, Person, string>(nameof(Person.Name), p => p.Name, (l, text) => l.Text = text);
// any binding shape, two-way included:
nameBox.BindDataContext<TextBox, Person>((box, p) => box.Bind(p, nameof(p.Name), …));
```

While the context is not of the requested type no binding is made. It is not shown in the designer, as in WinForms.

### DataBindings and BindingContext

`DataBindings` (`ControlBindingsCollection`, made on first use) holds the control's Windows Forms bindings:
`box.DataBindings.Add("Text", customers, "Name", true, DataSourceUpdateMode.OnPropertyChanged)` shows the
current customer's name and writes edits back. `Add(Binding)`, `Remove`, `RemoveAt`, `Clear`, the indexer by
property name and `DefaultDataSourceUpdateMode` are as in WinForms; a property bound twice, or a name that
resolves nowhere, throws `ArgumentException` at the `Add`. `BindingContext` (`BindingContext?`) gives the
controls below it one `CurrencyManager` per data source, so the controls of a form bound to the same list move
together; a control uses its own, else its parent's, and one without a parent makes its own until it is added.
Neither is shown in the designer. Names resolve without reflection, through `[Bindable]` or compiled members —
see [MVVM — Windows Forms bindings](../mvvm.md#windows-forms-bindings--databindings).

### Support types

`Padding` (a 16-byte `readonly record struct`, used by `Margin` and `Padding`):

| Member | Description |
|---|---|
| `All` | The uniform value when all sides agree, otherwise `-1`; `new Padding { All = n }` sets every side |
| `Horizontal` / `Vertical` / `Size` | `Left + Right` / `Top + Bottom` / both as a `Size` |
| `Empty` | No spacing on any side |
| `+` / `-` / `Add` / `Subtract` | Side-by-side sum and difference |
| `Left` / `Top` / `Right` / `Bottom` | The four sides |
| `Padding(int left, int top, int right, int bottom)` / `Padding(int all)` | Per-side or uniform spacing in pixels |

`ControlCollection` (implements `IReadOnlyList<Control>`):

| Member | Description |
|---|---|
| `Add(Control)` | Appends and sets the child's `Parent` to the owner; realizes the child's subtree immediately when the owner is already live |
| `AddRange(params Control[])` | Adds several controls in order |
| `Clear()` | Removes every child, clearing parents and disposing their peer trees |
| `Contains(Control)` | Whether the control is a direct child |
| `Count` / `this[int]` / `this[string]` | Number of children / child at index / first child of that `Name` (ignoring case), or `null` |
| `IndexOf(Control)` / `GetChildIndex(Control[, bool])` / `SetChildIndex(Control, int)` | A child's position (-1, or an exception unless `false` is passed) and moving it there; see `Controls` members above |
| `IndexOfKey` / `ContainsKey` / `RemoveByKey` | Finding and removing the first child of a `Name` (ignoring case) |
| `Owner` | The control the collection belongs to |
| `Remove(Control)` / `RemoveAt(int)` | Removes, clears `Parent` and disposes the child's peer tree; `Remove` returns whether it was present |

Input and event-argument types (used chiefly by [owner-drawn controls](../custom-controls.md)):

| Type | Description |
|---|---|
| `PaintEventArgs` | `Graphics` (`IGraphics` surface) + `ClipRectangle`; `IDisposable`, but `Dispose()` does nothing: the graphics belong to whoever made the arguments |
| `ControlEventArgs` | `Control`: the child a `ControlAdded`/`ControlRemoved` is about |
| `LayoutEventArgs` | `AffectedControl` + `AffectedProperty`: what asked for a `Layout` pass (either may be `null`); `AffectedComponent` is `AffectedControl` as an `object` |
| `MouseEventArgs` | `Button`, `X`/`Y`/`Location` (client space), wheel `Delta`, plus `Modifiers` with `Shift`/`Control`/`Alt` helpers for selection gestures |
| `KeyEventArgs` | `KeyCode`, `Modifiers` (+ `Shift`/`Control`/`Alt` helpers), combined `KeyData`, settable `Handled`; `SuppressKeyPress` (sets `Handled` too) drops the character the key types, so no `KeyPress` follows; a `KeyEventArgs(Keys keyData)` constructor splits the modifier bits off |
| `KeyPressEventArgs` | Typed `KeyChar`, settable as in WinForms (the handlers after it and `OnKeyPress` see the new character), settable `Handled` |
| `PreviewKeyDownEventArgs` | `KeyData`, `KeyCode`, `KeyValue`, `Modifiers`, `Shift`/`Control`/`Alt`, settable `IsInputKey` |
| `KeysConverter` | `TypeConverter` between `Keys` and WinForms' shortcut text (`"Ctrl+Shift+S"`, `"PgDn"`, `"(none)"`) or an `Enum[]` of its terms; `IComparer` by that text; WinForms' invariant names, no reflection |
| `InvalidateEventArgs` | `InvalidRect`: the part an `Invalidate` asked to repaint |
| `MouseButtons` / `KeyModifiers` | Flags enums: `Left`/`Right`/`Middle`; `Shift`/`Control`/`Alt` |
| `Keys` | Virtual keys the toolkit reacts to (Win32 virtual-key numbers): navigation, `Space`, `Enter`, `Escape`, `Back`, `Tab`, `Insert`, `Delete`, digits, letters, function keys and numpad `Multiply`/`Add`/`Subtract` |

## Differences from System.Windows.Forms.Control

- **Mouse events, partly.** `Control` exposes `MouseMove`/`MouseEnter`/`MouseLeave`/`MouseHover` for every control, and `MouseDown`/`MouseUp`/`MouseWheel`/`MouseClick`/`MouseDoubleClick`/`DoubleClick` for owner-drawn controls; native widgets consume their own button/wheel input, so those do not surface for them (the same limit as native key preview). Every native widget but the `WebView` raises `KeyDown`, `KeyPress` and `KeyUp` (and `PreviewKeyDown`, and the form's preview) before it acts on the key. A `KeyPress` handler can keep the character from the widget; the character it assigns to `KeyChar` reaches the widget on Win32 only. `SuppressKeyPress` drops the character on every backend: owner-drawn controls drop the next `KeyPress`; a native `TextBox` on Win32 takes the queued `WM_CHAR` back out, as WinForms does, while GTK and Cocoa never type a handled key's character (there `Handled` alone already keeps it from the box).
- **Key events fire before `OnKey…`, not from inside it.** WinForms raises `KeyDown` from `OnKeyDown`, so an override that skips `base` silences the event. Here the event is raised first and the `OnKey…` override is the control's own handling, so every built-in control raises its key events whether or not its override calls `base`; a handler's `Handled` skips the override, the way it suppresses a native control's default handling in WinForms. Space on a button keeps WinForms' order, on native and owner-drawn buttons alike: `Click`, then `KeyUp`, whose `Handled` comes too late to prevent the click (the form's previewed `KeyUp` does prevent it).
- **No `MouseDoubleClick` and no click counts** — `MouseEventArgs` carries no `Clicks`; controls that need a double-click gesture (e.g. the grid) detect it themselves.
- **Validation is run by the form.** WinForms has every `ContainerControl` track its own active and unvalidated control; here the `Form` tracks the focus for its whole tree and a `UserControl` contributes its `AutoValidate`, which gives the same results. `ValidateChildren` walks the tab order, not the `Controls` collection order, and recurses into every control that has children.
- **`Handle` does not create the handle, and `CreateControl()` only realizes a control whose parent is realized.** WinForms creates the window on first `Handle` access or `CreateControl()`; here realization stays owned by the form, so `Handle` is `0` until the form is shown — subscribe to `HandleCreated` instead. Lightweight owner-drawn children answer with their canvas, not a separate window per WinForms control.
- **`BringToFront`/`SendToBack` re-create the moved control's native widget** to restack it, and the toolkit's top is the *end* of `Controls`. `Controls.SetChildIndex` re-creates the widgets from the lower of the two positions on, so its index keeps WinForms' docking order while index 0 is the bottom of the z-order, not the top. A `Panel`, `GroupBox` or `Form` with `ChildOrder = ContainerChildOrder.WindowsForms` has WinForms' order: index 0 on top, `BringToFront` to the start; there, a child added to a shown container goes under the siblings it overlaps at that moment. **Changed on Windows (#1174):** without `ChildOrder` the first child added used to cover the later ones there, `BringToFront` put a control under its siblings and `SendToBack` over them; now the last child is on top as on GTK and macOS. A window whose children overlap and that made up for the old order, by adding them the other way round or by calling `SendToBack` to raise one, has to drop that. Tab order, docking and what a UI Automation client such as Narrator reads stay as they were.
- **`ClientSize` is the whole size on a control.** WinForms leaves out a border or scroll bars a control draws in its non-client area (a `Fixed3D` panel, a multiline text box); a toolkit control draws them in its client area, so `ClientSize` equals `Size` there, and setting it sets `Size`.
- **Key preprocessing runs where the form's key chain runs.** `ProcessCmdKey` and `ProcessDialogKey` are asked for keys on owner-drawn controls and on native widgets, which offer every key to the core before they act on it, on Win32, GTK, Cocoa and headless alike; only the `WebView` keeps its keys. `ProcessKeyPreview` and the message-level `PreProcessMessage` are not there.
- **`Refresh()` is not synchronous** and `Invalidate` is a no-op on native-widget controls (see painting, above).
- **`CreateGraphics` draws at once only on Win32.** It returns the toolkit's `ControlGraphics` (`IGraphics`), not a GDI+ `Graphics`. GTK 3 and Cocoa show its drawing at the owner-drawn control's next repaint and keep it until the control is invalidated. They drop it on a native control. Measuring works everywhere.
- **`DoDragDrop` is `void` and non-blocking** — no nested loop, no returned effect (see drag and drop, above).
- **Drag feedback where the platform asks for it.** `QueryContinueDrag` and `GiveFeedback` follow the in-process drag on every backend, and OLE's `IDropSource` once a file drag is handed to Windows (the toolkit installs its own drop source only for a source that listens to either event, so other drags keep the shell's default and its drag-image cursors). The in-process drag shows no drag cursors of its own, so `UseDefaultCursors` changes nothing there. A drag handed to GTK reports `GiveFeedback` only (GDK asks a source nothing else), and one handed to macOS neither — AppKit gives a dragging source no veto and no per-move effect.
- **`Paint` is raised after `OnPaint`, not from it.** WinForms raises `Paint` from `Control.OnPaint`, so an override that skips `base` silences it; here the owner-drawn `OnPaint` is the control's drawing and the event follows it either way. Native widgets raise no `Paint` (see above). `OnLayout(LayoutEventArgs)` does not exist: the layout engine is the toolkit's own, and the `Layout` event is its hook.
- **`BackgroundImage` is drawn by the toolkit.** A platform widget cannot paint one, so a button, label, check box, radio button or group box with a background image is owner-drawn while it has it; the controls whose content covers the whole client area (text boxes, list boxes, trees, grids, combo boxes) keep the property but do not show it, as in WinForms. A right-to-left form still shows its image (WinForms skips it on a mirrored form). `UseWaitCursor` is not on `Control` itself: the `Hawkynt.NativeForms.WinForms` compatibility package adds it (set on the control and every child, as WinForms does), and the importer maps it there.
- **`Region` is kept, not applied.** The `Hawkynt.NativeForms.WinForms` compatibility package adds `Control.Region` (the importer maps it there): the control keeps the region, reads it back and repaints when it changes, but no backend (Win32, GTK, Cocoa, owner-drawn or native) shapes the control by it yet, so it stays rectangular and takes input over its whole bounds.
- **A custom control keeps its letters.** `IsInputChar` is `true` unless the control says otherwise. WinForms asks the window (`WM_GETDLGCODE`), which for a self-painted control answers no, so a mnemonic of the form takes letters typed into it until it overrides `IsInputChar`; here such a control types without the override, and one that is no input returns `false` to let plain letters activate mnemonics.
- **No message preprocessing, IME modes or handle re-creation.** `PreProcessMessage`, `ProcessKeyEventArgs`, `ReflectMessage`, `WindowTarget`, the IME mode members, `CreateHandle`/`RecreateHandle`, `RaiseKeyEvent`-style raising by event key, `OnPrint` and the bare `Control` constructors have no counterpart; `docs/winforms-api-coverage.md` gives each one's reason and what to use instead.
- **`DrawToBitmap` paints the owner-drawn controls only.** The compatibility package adds `Control.DrawToBitmap(bitmap, targetBounds)` (the importer maps it there): every owner-drawn control of the tree paints as on screen into an off-screen bitmap (`Bitmaps.Create`), children over their parent and clipped to the target, on every backend. A control drawn by a native widget has no off-screen rendering on Win32, GTK or Cocoa, so it is left out and what lies under it shows; a loaded image cannot be drawn on.
- **No `RegionChanged` or `StyleChanged`** — the compatibility `Region` raises no change event, and there are no `ControlStyles`, so nothing raises them; the importer drops their handlers.
- **`DpiChanged…Parent` follow the backend's notion of a scale change**: Win32 per-monitor `WM_DPICHANGED` and GTK's scale-factor or text-scale change raise them; Cocoa works in points and never does.

## Notes

Geometry members are views over the single `Bounds` field — `Left = 10` rewrites `Bounds`, so one field and one `SetBounds` call cover all seven members. All geometry is value-typed (`Rectangle`/`Point`/`Size`); an unrealized control is budget-tested to stay under 512 bytes (`AllocationBudgetTests`) — which is why flags pack into one word and the appearance slots allocate lazily.

Controls raise events only through null-checked handler slots, so an unsubscribed event costs nothing. The property-changed and lifecycle events keep their handlers in one `SparseEventList` per control — a key/handler pair per *subscribed* event, created on the first subscription and hung off the lazy pointer relay — never a field per event; `ControlChangedEventsTests` asserts that flipping their properties on 10 000 unsubscribed controls allocates nothing.

Behavior is fully testable without a display: realize against the headless backend (`Application.Run(form, new HeadlessBackend())`) and assert against the recorded peers — see [../custom-controls.md](../custom-controls.md) and `NativeForms.Tests/RealizationTests.cs`.
