# TabControl / TabPage

> An owner-drawn tab control: a themed header strip — caption and optional icon per tab, accent

![TabControl / TabPage in the NativeForms demo](../screenshots/05-layout.png)
> underline on the active tab, hover feedback, scroll arrows on overflow — over pages that are real
> nested containers hosting native child peers. Exactly one page is visible at a time.

`Hawkynt.NativeForms.TabControl` · strategy: **owner-drawn** · peer: `ICanvasPeer`

## Usage

```csharp
var tabs = new TabControl { Bounds = new(10, 10, 300, 200) };

var general = new TabPage("General");
general.Controls.Add(new Button { Text = "Apply", Bounds = new(10, 10, 80, 24) });
tabs.TabPages.AddRange(general, new TabPage("Advanced"));

tabs.SelectedIndexChanged += (_, _) => Console.WriteLine(tabs.SelectedIndex);
form.Controls.Add(tabs);
```

Icon headers use the shared `ImageList` pattern — raw-ARGB images referenced per page:

```csharp
var icons = new ImageList(16);            // 16×16 icons
general.ImageIndex = icons.Add(iconArgb); // int[] of width*height ARGB pixels
tabs.ImageList = icons;
```

## API

### Properties

| Property | Type | Default | Description |
|---|---|---|---|
| `Alignment` | `TabAlignment` | `Top` | Which edge the header strip runs along — `Top`, `Bottom`, `Left` or `Right`. |
| `Appearance` | `TabAppearance` | `Normal` | `Normal` tabs over a framed page, `Buttons` (raised push buttons, the selected one pressed) or `FlatButtons` (frameless buttons with dividers; pressed when selected, framed when hovered), in the theme's button style. |
| `DrawMode` | `TabDrawMode` | `Normal` | `OwnerDrawFixed` paints each tab's background, raises `DrawItem` for its content, then frames the tab, as Windows does, so a handler's background never covers the frame. `State` carries `Focus` only while the window shows focus cues (after the keyboard was used), so `e.State == DrawItemState.Selected` holds for the selected tab of a freshly shown form, as in Windows Forms. |
| `HeaderHeight` | `int` (get) | theme row height + 2 × `ItemPadding.Y` | Pixel height of one row of horizontal tabs (`ItemSize.Height` when set), and the height of each stacked side tab. |
| `HotTrack` | `bool` | `false` | Paints the hovered caption in the theme's accent colour (hover feedback itself is always on). |
| `ImageList` | `ImageList?` | `null` | The icons referenced by each page's `ImageIndex` (or its `ImageKey` string; index wins). |
| `ItemPadding` | `Point` | `(10, 3)` | Space around each caption: `X` before and after, `Y` above and below — WinForms' `TabControl.Padding`. |
| `ItemSize` | `Size` | `Empty` | Logical (96-DPI) tab size, DPI-scaled. A height sets the row height (a side strip's width); a width sets every tab's length while `SizeMode` is `Fixed`. |
| `Multiline` | `bool` | `false` | Wraps tabs that do not fit into further rows (columns on a side strip) instead of scrolling; the selected row moves next to the page. |
| `RightToLeftLayout` | `bool` | `false` | With `RightToLeft` resolving to `Yes`, the tabs run from the right and a `Left`/`Right` strip moves to the other side, the pages with it. See [right-to-left layout](control.md#right-to-left). |
| `RowCount` | `int` (get) | `1` | The rows of tabs the strip shows. |
| `TabCount` | `int` (get) | `0` | The number of pages, `TabPages.Count`, as in WinForms. |
| `SelectedIndex` | `int` | `-1` | Index of the visible page, `-1` while there are no pages. Out-of-range values coerce to `-1`. |
| `SelectedTab` | `TabPage?` | `null` | The visible page; setting selects by `IndexOf`. |
| `ShowCloseButtons` | `bool` | `false` | Whether each tab paints an × close button that the caption makes room for. |
| `ShowToolTips` | `bool` | `false` | Pops up the hovered page's `ToolTipText` with the `ToolTip` component's delays. |
| `SizeMode` | `TabSizeMode` | `Normal` | `Normal` (caption-sized), `Fixed` (all tabs `ItemSize.Width`, or the widest caption while that is 0) or `FillToRight` (every row of a multiline strip stretched to the full length). |
| `TabPages` | `TabPageCollection` | empty | The pages, in tab order. Adding parents the page into `Controls`; the first page added becomes the selected one. |

### Events

| Event | Description |
|---|---|
| `Deselecting` | Raised first when the selection is about to change, for the page being left (`TabControlCancelEventArgs`: `TabPage`, `TabPageIndex`, `Action`); `Cancel` keeps it selected and stops every later event. `Deselected` follows at once. |
| `RightToLeftLayoutChanged` | Raised after `RightToLeftLayout` changed. |
| `Selecting` | Raised after `Deselected` for the page being selected, with `SelectedIndex` already the new one; `Cancel` goes back to the page left. |
| `Deselected` | Raised for the page that is left (`TabControlEventArgs`), while it is still the selected one. |
| `Selected` | Raised after `Selecting` for the page now selected, before `SelectedIndexChanged`. |
| `DrawItem` | Raised per tab while `DrawMode` is `OwnerDrawFixed` (`DrawItemEventArgs`: `IGraphics Graphics`, `Index`, `Bounds`, `State`, `Font`, `ForeColor`, `BackColor`, `DrawBackground()`, `DrawFocusRectangle()`); the surface is clipped to the tab and the one argument instance is reused, so owner drawing allocates nothing. The strip is drawn again when its window starts or stops showing focus cues, so the selected tab gains `Focus` at the first Tab. |
| `SelectedIndexChanged` | Raised when `SelectedIndex` changes — including when removing the selected page hands the selection to a neighbor. Not raised when re-assigning the current index. |
| `TabClosed` | Raised after a close button removed its page. |
| `TabClosing` | Raised when a tab's close button is pressed, before the page is removed; a handler can veto by setting `Cancel`. |

`GetTabRect(int index)` returns a tab's header rectangle from the latest arrangement (empty while it
is scrolled away). `SelectTab(index | page | name)` selects a page and
`DeselectTab(index | page | name)` moves the selection off one, to the next page or from the last back to the first
(both throw for something that is no page); `RemoveAll()` removes every page and `GetControl(index)` is the page at an
index. Subclasses can override `GetToolTipText(object)` (the tip of a tab), `GetItems()` (the pages) and
`UpdateTabSelection(bool)` (shows the selected page; the focus argument is not used).

`TabPageCollection` is an `IReadOnlyList<TabPage>` with `Add(page | text | key, text[, imageIndex | imageKey])`,
`AddRange`, `Insert(index, page | text | key, text[, imageIndex | imageKey])` (the selected page stays selected),
`Remove`, `RemoveAt`, `RemoveByKey`, `Clear`, `IndexOf`, `Contains`, `IndexOfKey`, `ContainsKey`, `this[key]` (by
`Name`, ignoring case; `null` when none) and an index setter that puts another page in a page's place. Inherits the common members of [`Control`](control.md), plus the owner-drawn surface of
`OwnerDrawnControl` (`Invalidate`, `Focus`).

### TabPage

One page: a [`Panel`](panel.md) whose inherited `Text` is the tab caption and whose children fill
the tab control's content area. Constructors: `TabPage()` and `TabPage(string text)`. `TabPage.GetTabPageOfComponent(object)` is the page a control sits on (`null` for none). A long page scrolls with the
inherited `AutoScroll` (and `AutoScrollMargin`, `AutoScrollMinSize`, `Scroll`, …), as a WinForms tab page does.

| Property | Type | Default | Description |
|---|---|---|---|
| `ImageIndex` | `int` | `-1` | Index of this page's icon in the owning `TabControl.ImageList`, `-1` for none. Painted before the caption in the header. |
| `ImageKey` | `string?` | `null` | Key of the icon in the owning `ImageList`, used while `ImageIndex` is unset. |
| `ToolTipText` | `string` | `""` | Shown over the tab while the owning `TabControl.ShowToolTips` is on. |

## Notes

- **Default size.** A new tab control is 200×100, the Windows Forms `DefaultSize`.
- Pages are real nested children — each realizes its own canvas peer, and its children realize as
  native peers inside it. Switching pages only flips peer visibility; removing a page disposes its
  peer tree and restores its stand-alone `Visible` default.
- The tab control owns each page's bounds: the content area below the header is re-applied on
  realization, on resize and on every switch. Changing a page's `Text` or `ImageIndex` repaints the
  header.
- `Alignment` moves the strip to any edge. `Top`/`Bottom` lay the tabs out horizontally with widths
  measured from the captions; `Left`/`Right` run a vertical strip whose width is the widest caption
  and stack the tabs as themed rows, drawing each caption horizontally (the toolkit has no
  rotated-text primitive, so side tabs read left-to-right rather than rotated). The active tab's
  accent bar always sits on the edge that faces the content.
- When the tabs outgrow the strip they appear with two arrow buttons at its trailing end — left/right
  for a horizontal strip, up/down for a vertical one — that scroll one tab per click; the strip snaps
  back to the first tab once everything fits again.
- Keyboard (the control is focusable): Ctrl+Tab / Ctrl+Shift+Tab cycle with wraparound, Left/Right
  move the selection without wrapping. A left-click on a header selects its tab; clicks below the
  header go to the page.
- Header hit zones come from the most recent arrangement — every paint and layout pass, and every
  selection change, re-measures the captions.
- The selection events fire once the control is shown, in the Windows Forms order: `Deselecting` →
  `Deselected` → `Selecting` → `Selected` → `SelectedIndexChanged`. Before that (setting
  `SelectedIndex` while building the form) only `SelectedIndexChanged` fires. Removing
  the selected page hands the selection on with `SelectedIndexChanged` alone. With
  [`Application.ControlBehavior`](application.md#events-of-changes-made-in-code) = `WindowsForms` nothing fires before the
  control is shown, and removing the selected page selects the first one with all five, the first two for no page (index -1).
- `Multiline` keeps Windows' row order: the row holding the selected tab always sits next to the page,
  and the other rows rotate behind it.
- Painted with the platform `ITheme` (`HeaderBackground`, `ControlBackground`, `Accent`, `Border`,
  `HeaderText`, `ControlText`, `DefaultFont`); testable headlessly through the test backend's
  recording canvas.
- `ShowCloseButtons` gives every tab an × the caption reserves room for; a click raises the
  cancelable `TabClosing`, and unless a handler vetoes it the page is removed and `TabClosed` follows.
  The close box is hit-tested ahead of selection, so clicking the × closes rather than selects.

## Differences from System.Windows.Forms.TabControl

- **`Alignment` covers all four edges but `Left`/`Right` draw captions horizontally** rather than
  rotating them (no rotated-text primitive). `ItemSize` keeps the WinForms geometry on a side strip
  (its height is the strip's width, its width each tab's height in `Fixed` mode), so imported layouts
  keep their page bounds; long captions clip rather than rotate.
- **`Padding` is `ItemPadding`**: WinForms hides `Control.Padding` behind a `Point` on `TabControl`;
  the toolkit keeps `Padding` as the control's padding and names the caption spacing `ItemPadding`
  (the importer renames it). Its default is (10, 3) rather than WinForms' (6, 3). The WinForms importer writes WinForms' default out where a form leaves it unset (#546).
- **`DrawItemEventArgs.Graphics` is the toolkit's `IGraphics`**, not GDI+.
- **`RightToLeftLayout` mirrors the drawn strip and the pages together**; `GetTabRect` answers in
  the control's own (mirrored) coordinates, as WinForms does on a mirrored window.
- Single-line strips that overflow scroll behind arrow buttons, as before.
- **`Controls.Add` routes into `TabPages`**: adding a `TabPage` through either collection keeps both
  in sync, and adding a non-`TabPage` child throws `InvalidOperationException` — put content on a
  page, exactly like WinForms' designer enforces.
