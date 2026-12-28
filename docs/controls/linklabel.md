# LinkLabel

> A label whose text holds one or more hyperlinks — each with its own data, enabled and visited state — painted in the theme's link colours and raising `LinkClicked` with the link clicked, or opened with Enter/Space when focused.

![LinkLabel in the NativeForms demo](../screenshots/01-basics.png)

`Hawkynt.NativeForms.LinkLabel` · derives from [`Label`](label.md) · strategy: **native for the plain single link, owner-drawn otherwise** · peer: `ILinkLabelPeer` or `ICanvasPeer`

## Usage

```csharp
var link = new LinkLabel { Text = "Read the notes or the manual", AutoSize = true, Bounds = new(20, 20, 1, 1) };
link.Links.Add(9, 5, "https://example.test/notes");
link.Links.Add(22, 6, "https://example.test/manual");
link.LinkClicked += (_, e) =>
{
    OpenBrowser((string)e.Link!.LinkData!);
    e.Link.Visited = true;
};
form.Controls.Add(link);
```

## API

### Properties

| Name | Type | Default | Description |
|---|---|---|---|
| `LiveSetting` | `AutomationLiveSetting` | `Off` | Whether a screen reader announces the new text when it changes; inherited from [`Label`](label.md). |
| `Links` | `LinkLabel.LinkCollection` | one link over the text | The links, in text order. A new label holds one link over its whole text; the first `Links.Add` replaces it. Links may not overlap — `Add` throws `InvalidOperationException` and leaves the collection as it was. |
| `LinkArea` | `LinkArea` | `(0, text length)` | The range of the first link. Setting it replaces every link with one over that range (length -1 runs to the end of the text); `new LinkArea(0, 0)` removes them all. |
| `LinkBehavior` | `LinkBehavior` | `SystemDefault` | When links are underlined: `SystemDefault` and `AlwaysUnderline` always, `HoverUnderline` only the link under the pointer, `NeverUnderline` never. |
| `LinkColor` | `Color` | `Empty` | A link at rest. `Empty` takes the theme's `Accent`. |
| `ActiveLinkColor` | `Color` | `Empty` | A link while it is pressed. `Empty` shades the accent 30 % toward `ControlText`. |
| `VisitedLinkColor` | `Color` | `Empty` | A link whose `Visited` is set. `Empty` shades the accent 50 % toward `DisabledText`. |
| `DisabledLinkColor` | `Color` | `Empty` | A disabled link, or every link of a disabled label. `Empty` takes the theme's `DisabledText`. |
| `LinkVisited` | `bool` | `false` | The first link's `Visited` flag. Not set automatically — flip it in your `LinkClicked` handler. |
| `Visited` | `bool` | `false` | Alias for `LinkVisited` (the pre-rename spelling). Prefer `LinkVisited`. |

Every [`Label`](label.md) member applies: `TextAlign` (default `TopLeft`, as in Windows Forms), `AutoSize`, `AutoEllipsis`, `BorderStyle`, `Image`/`ImageAlign`/`ImageList`/`ImageIndex`/`ImageKey`, `TextImageRelation` and `UseMnemonic`.

### `LinkLabel.Link`

| Name | Type | Description |
|---|---|---|
| `Start`, `Length` | `int` | The range, in text elements of `Text` as written — a mnemonic `&` counts. Length -1 runs to the end. |
| `LinkData` | `object?` | What the link stands for, typically the address to open. |
| `Name` | `string` | The key `Links["name"]`, `ContainsKey`, `IndexOfKey` and `RemoveByKey` match (any case). |
| `Enabled` | `bool` | A disabled link is drawn in `DisabledLinkColor`, cannot be clicked and is skipped by Tab. |
| `Visited` | `bool` | Draws the link in `VisitedLinkColor`. |
| `Description`, `Tag` | `string?`, `object?` | Free for the application. |

### Events

| Name | Description |
|---|---|
| `LinkClicked` | `EventHandler<LinkLabelLinkClickedEventArgs>`: a link was pressed and released with any button, or Enter/Space was pressed while it had the focus. `e.Link` is the link, `e.Button` the mouse button (`Left` for the keyboard). |

A mouse click also raises the inherited `Click` — first, then `LinkClicked`, as in Windows Forms — anywhere on the label.

### For derived link labels

`PointInLink(x, y)` (protected) returns the link at a point in client coordinates, or `null`. `OverrideCursor`
(protected) is the cursor shown in place of `Cursor`'s own: the label sets the hand while the pointer rests on an
enabled link and `null` elsewhere; a derived label may set its own. `new LinkLabel.LinkCollection(label)` is a view
onto the same links as `label.Links`.

### Keyboard

The label is a tab stop. On focus the first enabled link takes the focus ring. Tab and Right/Down move it to the next link, Shift+Tab and Left/Up to the previous one; on the last (or first) link Tab leaves the label for the next control. Enter and Space activate the focused link; the label claims Enter, so it wins over the form's `AcceptButton`.

## Native widget promotion

| Name | Type | Default | Description |
|---|---|---|---|
| `IsNativeWidget` | `bool` (get) | — | Whether the control is currently backed by a real platform hyperlink. |
| `UseNativeWidget` | `bool?` | `null` | Overrides [`Application.PreferNativeWidgets`](application.md) for this control. |

The plain case — one enabled link over the whole text, the default colours and `LinkBehavior`, and no
image, border, padding, `AutoEllipsis` or mnemonic `&` — is a real platform hyperlink (Win32 `SysLink`,
GTK `GtkLinkButton`, Cocoa). Anything beyond it moves the label to the painter, and back when it is undone;
the swap keeps every property.

**Neither platform is allowed to follow the link itself**, because `LinkClicked` is the application's hook:
GTK is handed an empty URI and told the activation was handled, and the Windows `SysLink` gets an anchor
with no `href`. An activation raises `Click` and then `LinkClicked` with the one link.

`UseNativeWidget` itself is read at realization only. See [PRD §12](../PRD.md#12-native-peer-promotion-opt-into-real-widgets-where-the-platform-has-one).

## Notes

- **Default size.** A new link label is 100×23, the Windows Forms `DefaultSize` it inherits from `Label`.
- The painted label cuts its caption into runs at every link boundary and line break once per change — text, size, font, alignment, links, image — so painting and hit testing reuse it and a repaint allocates nothing (`PaintAllocationTests`).
- Text wraps by the `Label` rule. Under `AutoEllipsis` the last line that fits ends in "…", drawn in the colour of the text it stands in for, and the tip shows the whole text.
- Hit testing is per link: hover and clicks count only on a link's own runs. Over an enabled link the cursor is `Cursors.Hand`.
- `LinkLabelTests` and `NativeLinkLabelPromotionTests` pin painting, the colours, `LinkBehavior`, several links, `LinkArea`, Tab navigation and the promotion gate headlessly.

## Differences from System.Windows.Forms.LinkLabel

- `LinkClicked` is an `EventHandler<LinkLabelLinkClickedEventArgs>`; a designer file's `new LinkLabelLinkClickedEventHandler(this.handler)` imports as `this.handler`.
- Unset colours follow the platform theme rather than fixed blues and reds, so the link matches the host desktop.
- Hovering does not change a link's colour; `HoverUnderline` is the hover cue.
- Space activates the focused link as well as Enter.
- `FlatStyle` is kept and round-trips, but a label looks the same in every style.
